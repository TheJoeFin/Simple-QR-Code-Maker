using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ImageMagick;
using Simple_QR_Code_Maker.Models;
using System.Drawing;

using Simple_QR_Code_Maker.Helpers;

namespace Simple_QR_Code_Maker.ViewModels;

public partial class AdvancedToolsViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorkflowPickerVisible))]
    [NotifyPropertyChangedFor(nameof(IsSampleBlackPointWorkflowVisible))]
    [NotifyPropertyChangedFor(nameof(IsSampleWhitePointWorkflowVisible))]
    [NotifyPropertyChangedFor(nameof(IsPerspectiveWorkflowVisible))]
    [NotifyPropertyChangedFor(nameof(IsCutOutWorkflowVisible))]
    [NotifyPropertyChangedFor(nameof(IsUnwarpWorkflowVisible))]
    [NotifyPropertyChangedFor(nameof(IsUnwarpMode))]
    [NotifyPropertyChangedFor(nameof(IsAnyToolActive))]
    public partial AdvancedToolWorkflow ActiveWorkflow { get; set; } = AdvancedToolWorkflow.None;

    public bool IsWorkflowPickerVisible => ActiveWorkflow == AdvancedToolWorkflow.None;
    public bool IsSampleBlackPointWorkflowVisible => ActiveWorkflow == AdvancedToolWorkflow.SampleBlackPoint;
    public bool IsSampleWhitePointWorkflowVisible => ActiveWorkflow == AdvancedToolWorkflow.SampleWhitePoint;
    public bool IsPerspectiveWorkflowVisible => ActiveWorkflow == AdvancedToolWorkflow.PerspectiveCorrection;
    public bool IsCutOutWorkflowVisible => ActiveWorkflow == AdvancedToolWorkflow.CutOutRegion;
    public bool IsUnwarpWorkflowVisible => ActiveWorkflow == AdvancedToolWorkflow.UnwarpQrCode;
    public bool IsUnwarpMode => ActiveWorkflow == AdvancedToolWorkflow.UnwarpQrCode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(QrVersionDouble))]
    public partial int QrVersion { get; set; } = 10;

    // Double façade so NumberBox/Slider can bind directly (Value is double in WinUI).
    public double QrVersionDouble
    {
        get => QrVersion;
        set => QrVersion = Math.Clamp((int)Math.Round(value), 10, 40);
    }

    partial void OnQrVersionChanged(int value)
    {
        if (IsUnwarpMode)
        {
            InitializeUnwarpPoints();
            UnwarpPointsClearedRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public List<UnwarpControlPoint> UnwarpControlPoints { get; private set; } = [];

    private UnwarpControlPoint? _activeUnwarpPoint;

    public UnwarpControlPoint? NextUnwarpPoint =>
        _activeUnwarpPoint ?? UnwarpControlPoints.FirstOrDefault(p => !p.IsPlacedOrEstimated);

    public void SetActiveUnwarpPoint(UnwarpControlPoint? pt)
    {
        _activeUnwarpPoint = pt;
        RefreshUnwarpProperties();
    }

    public bool AllCornersPlaced =>
        UnwarpControlPoints.Where(p => p.Kind == UnwarpPointKind.OuterCorner).All(p => p.IsPlacedOrEstimated);

    public bool IsUnwarpComplete =>
        UnwarpControlPoints.Count > 0 && UnwarpControlPoints.All(p => p.IsPlacedOrEstimated);

    public bool IsNextUnwarpPointAlignment =>
        NextUnwarpPoint?.Kind == UnwarpPointKind.AlignmentPattern;

    public int PlacedCount => UnwarpControlPoints.Count(p => p.IsPlacedOrEstimated);
    public int TotalPoints => UnwarpControlPoints.Count;

    public string UnwarpPointSummary
    {
        get
        {
            int alignmentCount = UnwarpControlPoints.Count(p => p.Kind == UnwarpPointKind.AlignmentPattern);
            if (alignmentCount == 0)
                return "Advanced_NoAlignmentPoints".GetLocalized();
            return "Advanced_AlignmentPointCount".FormatCountLocalized(alignmentCount);
        }
    }

    public string CurrentUnwarpInstruction
    {
        get
        {
            UnwarpControlPoint? next = NextUnwarpPoint;
            if (next == null)
                return TotalPoints == 0
                    ? "Advanced_UnwarpSetup".GetLocalized()
                    : "Advanced_UnwarpReady".GetLocalized();

            if (next.Kind == UnwarpPointKind.OuterCorner)
                return "Advanced_UnwarpNextCorner".FormatLocalized(next.OrderIndex + 1, next.Label);

            var alignments = UnwarpControlPoints.Where(p => p.Kind == UnwarpPointKind.AlignmentPattern).ToList();
            int alignIndex = alignments.IndexOf(next) + 1;
            return "Advanced_UnwarpNextAlignment".FormatLocalized(alignIndex, alignments.Count, next.Label);
        }
    }

    public event EventHandler? UnwarpPointsClearedRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    public partial bool IsGrayscaleEnabled { get; set; } = false;

    partial void OnIsGrayscaleEnabledChanged(bool value)
    {
        if (value && !IsProcessing)
            _ = ApplyProcessingAsync();
    }

    [RelayCommand]
    private void ApplyGrayscale() => IsGrayscaleEnabled = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    public partial bool IsInvertEnabled { get; set; } = false;

    partial void OnIsInvertEnabledChanged(bool value)
    {
        if (value && !IsProcessing)
            _ = ApplyProcessingAsync();
    }

    [RelayCommand]
    private void ApplyInvert() => IsInvertEnabled = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    public partial double ContrastValue { get; set; } = 0.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    public partial double BlackPointLevel { get; set; } = 0.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    public partial double WhitePointLevel { get; set; } = 100.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    public partial double BorderPercent { get; set; } = 0.0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(IsAnyToolActive))]
    [NotifyPropertyChangedFor(nameof(CanApplyPerspectiveWorkflow))]
    public partial bool IsPerspectiveCorrectionMode { get; set; } = false;

    partial void OnIsPerspectiveCorrectionModeChanged(bool value)
    {
        if (value)
        {
            IsEyedropperBlackMode = false;
            IsEyedropperWhiteMode = false;
            IsCutOutRegionMode = false;
            System.Diagnostics.Debug.WriteLine("Perspective Correction Mode activated - other tools deactivated");
        }
        else
        {
            ClearPerspectiveSelection();
            System.Diagnostics.Debug.WriteLine("Perspective Correction Mode deactivated");
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyToolActive))]
    public partial bool IsCutOutRegionMode { get; set; } = false;

    partial void OnIsCutOutRegionModeChanged(bool value)
    {
        if (value)
        {
            IsEyedropperBlackMode = false;
            IsEyedropperWhiteMode = false;
            IsPerspectiveCorrectionMode = false;
        }
        else
        {
            ClearCutOutSelectionInternal();
        }
    }

    public System.Drawing.Point? CutOutStartPoint { get; private set; }
    public System.Drawing.Point? CutOutEndPoint { get; private set; }
    public bool HasCutOutSelection => CutOutStartPoint.HasValue && CutOutEndPoint.HasValue;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentCornerInstruction))]
    [NotifyPropertyChangedFor(nameof(CurrentCornerNumber))]
    [NotifyPropertyChangedFor(nameof(IsCornerSelectionComplete))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(CanApplyPerspectiveWorkflow))]
    public partial Point? TopLeftCorner { get; set; } = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentCornerInstruction))]
    [NotifyPropertyChangedFor(nameof(CurrentCornerNumber))]
    [NotifyPropertyChangedFor(nameof(IsCornerSelectionComplete))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(CanApplyPerspectiveWorkflow))]
    public partial Point? TopRightCorner { get; set; } = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentCornerInstruction))]
    [NotifyPropertyChangedFor(nameof(CurrentCornerNumber))]
    [NotifyPropertyChangedFor(nameof(IsCornerSelectionComplete))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(CanApplyPerspectiveWorkflow))]
    public partial Point? BottomRightCorner { get; set; } = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentCornerInstruction))]
    [NotifyPropertyChangedFor(nameof(CurrentCornerNumber))]
    [NotifyPropertyChangedFor(nameof(IsCornerSelectionComplete))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(CanApplyPerspectiveWorkflow))]
    public partial Point? BottomLeftCorner { get; set; } = null;

    public string CurrentCornerInstruction
    {
        get
        {
            if (!IsPerspectiveCorrectionMode) return "Advanced_SelectTopLeft".GetLocalized();
            if (TopLeftCorner == null) return "Advanced_SelectTopLeft".GetLocalized();
            if (TopRightCorner == null) return "Advanced_SelectTopRight".GetLocalized();
            if (BottomRightCorner == null) return "Advanced_SelectBottomRight".GetLocalized();
            if (BottomLeftCorner == null) return "Advanced_SelectBottomLeft".GetLocalized();
            return "Advanced_CornersSelected".GetLocalized();
        }
    }

    public int CurrentCornerNumber
    {
        get
        {
            if (TopLeftCorner == null) return 1;
            if (TopRightCorner == null) return 2;
            if (BottomRightCorner == null) return 3;
            if (BottomLeftCorner == null) return 4;
            return 0; // All complete
        }
    }

    public bool IsCornerSelectionComplete => CurrentCornerNumber == 0;
    public bool CanApplyPerspectiveWorkflow => IsPerspectiveCorrectionMode && IsCornerSelectionComplete && !IsProcessing;

    [ObservableProperty]
    public partial int BorderPixels { get; set; } = 20;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    public partial MagickColor? SelectedBlackPointColor { get; set; } = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    public partial MagickColor? SelectedWhitePointColor { get; set; } = null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyToolActive))]
    public partial bool IsEyedropperBlackMode { get; set; } = false;

    partial void OnIsEyedropperBlackModeChanged(bool value)
    {
        if (value)
        {
            IsEyedropperWhiteMode = false;
            IsPerspectiveCorrectionMode = false;
            IsCutOutRegionMode = false;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAnyToolActive))]
    public partial bool IsEyedropperWhiteMode { get; set; } = false;

    partial void OnIsEyedropperWhiteModeChanged(bool value)
    {
        if (value)
        {
            IsEyedropperBlackMode = false;
            IsPerspectiveCorrectionMode = false;
            IsCutOutRegionMode = false;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanApplyPerspectiveWorkflow))]
    public partial bool IsProcessing { get; set; } = false;

    // Track if there are pending changes that need to be applied
    public bool HasPendingChanges
    {
        get
        {
            // Check if any setting has been changed from default
            bool hasBasicChanges = IsGrayscaleEnabled || IsInvertEnabled || Math.Abs(ContrastValue) > 0.01;
            bool hasLevelChanges = Math.Abs(BlackPointLevel) > 0.01 || Math.Abs(WhitePointLevel - 100.0) > 0.01;
            bool hasEyedropperChanges = SelectedBlackPointColor != null || SelectedWhitePointColor != null;
            bool hasPerspectiveChanges = IsPerspectiveCorrectionMode && AllCornersSet();
            bool hasBorderChanges = BorderPercent > 0.01;
            bool hasUnwarpChanges = IsUnwarpMode && IsUnwarpComplete;

            return hasBasicChanges || hasLevelChanges || hasEyedropperChanges || hasPerspectiveChanges || hasBorderChanges || hasUnwarpChanges;
        }
    }

    // Track if any interactive tool is currently active
    public bool IsAnyToolActive => IsEyedropperBlackMode || IsEyedropperWhiteMode || IsPerspectiveCorrectionMode || IsCutOutRegionMode || IsUnwarpMode;

    /// <summary>
    /// The unmodified original image. Only used by "Reset All" to restore the baseline.
    /// </summary>
    private MagickImage? trueOriginalImage = null;

    /// <summary>
    /// The cumulative baseline. Each successful Apply advances this to include all
    /// previously-applied changes. New pending changes are applied on top of this.
    /// </summary>
    private MagickImage? baselineImage = null;

    private MagickImage? processedImage = null;

    private readonly Stack<MagickImage> _undoStack = new();
    private readonly Stack<MagickImage> _redoStack = new();

    public bool CanUndo => _undoStack.Count > 0 || HasPendingChanges;
    public bool CanRedo => _redoStack.Count > 0;

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(HasPendingChanges))
            UndoCommand.NotifyCanExecuteChanged();
    }

    public event EventHandler<MagickImage>? ImageProcessed;
    public event EventHandler? PerspectiveCornersClearedRequested;
    public event EventHandler<MagickImage>? RegionCutOut;
    public event EventHandler? CutOutSelectionClearedRequested;

    [RelayCommand]
    private void OpenBlackPointWorkflow() => ActivateWorkflow(AdvancedToolWorkflow.SampleBlackPoint);

    [RelayCommand]
    private void OpenWhitePointWorkflow() => ActivateWorkflow(AdvancedToolWorkflow.SampleWhitePoint);

    [RelayCommand]
    private void OpenPerspectiveWorkflow() => ActivateWorkflow(AdvancedToolWorkflow.PerspectiveCorrection);

    [RelayCommand]
    private void OpenCutOutWorkflow() => ActivateWorkflow(AdvancedToolWorkflow.CutOutRegion);

    [RelayCommand]
    private void OpenUnwarpWorkflow()
    {
        InitializeUnwarpPoints();
        ActivateWorkflow(AdvancedToolWorkflow.UnwarpQrCode);
    }

    [RelayCommand]
    private void UseEstimatedUnwarpPoint()
    {
        UnwarpControlPoint? next = NextUnwarpPoint;
        if (next == null || next.Kind != UnwarpPointKind.AlignmentPattern) return;
        next.IsEstimated = true;
        _activeUnwarpPoint = null;
        RefreshUnwarpProperties();
    }

    [RelayCommand]
    private void ClearUnwarpPoints()
    {
        InitializeUnwarpPoints();
        UnwarpPointsClearedRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(IsUnwarpComplete))]
    private async Task ApplyUnwarp()
    {
        if (baselineImage == null) return;
        IsProcessing = true;

        MagickImage image = baselineImage;
        var points = UnwarpControlPoints.ToList();
        var version = QrVersion;

        MagickImage result;
        try
        {
            result = await Task.Run(() =>
            {
                int dim = Helpers.QrAlignmentPatternHelper.GetDimension(version);

                // Base output size on the actual pixel span of the placed corners so small
                // images aren't massively upscaled and large images aren't capped too early.
                var orderedCorners = points
                    .Where(p => p.Kind == UnwarpPointKind.OuterCorner && p.PlacedImagePoint.HasValue)
                    .OrderBy(p => p.OrderIndex)
                    .Select(p => p.PlacedImagePoint!.Value)
                    .ToList();

                int outputSize;
                if (orderedCorners.Count == 4)
                {
                    static double Dist(System.Drawing.Point a, System.Drawing.Point b) =>
                        Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

                    double spanW = Math.Max(Dist(orderedCorners[0], orderedCorners[1]),
                                            Dist(orderedCorners[3], orderedCorners[2]));
                    double spanH = Math.Max(Dist(orderedCorners[0], orderedCorners[3]),
                                            Dist(orderedCorners[1], orderedCorners[2]));
                    double pixelsPerModule = Math.Max(spanW, spanH) / dim;
                    outputSize = Math.Clamp((int)(dim * pixelsPerModule), dim * 3, 1500);
                }
                else
                {
                    outputSize = Math.Min(dim * 10, 1500);
                }

                List<(Point src, PointF dst)> controlPts = BuildControlPointList(points, version, outputSize);
                return Helpers.ImageProcessingHelper.ApplyPolynomialUnwarp(image, controlPts, outputSize, outputSize);
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Unwarp failed: {ex.Message}");
            IsProcessing = false;
            return;
        }

        _undoStack.Push((MagickImage)baselineImage.Clone());
        _redoStack.Clear();
        baselineImage = (MagickImage)result.Clone();
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();

        IsProcessing = false;
        CloseActiveWorkflow();
        ImageProcessed?.Invoke(this, result);
    }

    [RelayCommand]
    private void CancelWorkflow() => CloseActiveWorkflow();

    public void CloseActiveWorkflow()
    {
        switch (ActiveWorkflow)
        {
            case AdvancedToolWorkflow.SampleBlackPoint:
                IsEyedropperBlackMode = false;
                break;
            case AdvancedToolWorkflow.SampleWhitePoint:
                IsEyedropperWhiteMode = false;
                break;
            case AdvancedToolWorkflow.PerspectiveCorrection:
                IsPerspectiveCorrectionMode = false;
                break;
            case AdvancedToolWorkflow.CutOutRegion:
                IsCutOutRegionMode = false;
                break;
            case AdvancedToolWorkflow.UnwarpQrCode:
                InitializeUnwarpPoints();
                UnwarpPointsClearedRequested?.Invoke(this, EventArgs.Empty);
                break;
        }

        ActiveWorkflow = AdvancedToolWorkflow.None;
    }

    private void ActivateWorkflow(AdvancedToolWorkflow workflow)
    {
        if (ActiveWorkflow == workflow)
            return;

        CloseActiveWorkflow();
        ActiveWorkflow = workflow;

        switch (workflow)
        {
            case AdvancedToolWorkflow.SampleBlackPoint:
                IsEyedropperBlackMode = true;
                break;
            case AdvancedToolWorkflow.SampleWhitePoint:
                IsEyedropperWhiteMode = true;
                break;
            case AdvancedToolWorkflow.PerspectiveCorrection:
                IsPerspectiveCorrectionMode = true;
                break;
            case AdvancedToolWorkflow.CutOutRegion:
                IsCutOutRegionMode = true;
                break;
            case AdvancedToolWorkflow.UnwarpQrCode:
                // IsUnwarpMode is derived from ActiveWorkflow; no separate bool needed.
                break;
        }
    }

    public void PlaceNextUnwarpPoint(System.Drawing.Point imagePoint)
    {
        UnwarpControlPoint? next = NextUnwarpPoint;
        if (next == null) return;
        next.PlacedImagePoint = imagePoint;
        next.IsEstimated = false;
        _activeUnwarpPoint = null;
        RefreshUnwarpProperties();
    }

    private void InitializeUnwarpPoints()
    {
        _activeUnwarpPoint = null;
        int version = Math.Clamp(QrVersion, 1, 40);
        int dim = Helpers.QrAlignmentPatternHelper.GetDimension(version);
        int outputSize = Math.Min(dim * 10, 1500);

        var pts = new List<UnwarpControlPoint>
        {
            new() { ModuleRow = 0, ModuleCol = 0, Kind = UnwarpPointKind.OuterCorner, Label = "Advanced_CornerTopLeft".GetLocalized(), OrderIndex = 0, IdealX = 0, IdealY = 0 },
            new() { ModuleRow = 0, ModuleCol = dim - 1, Kind = UnwarpPointKind.OuterCorner, Label = "Advanced_CornerTopRight".GetLocalized(), OrderIndex = 1, IdealX = outputSize, IdealY = 0 },
            new() { ModuleRow = dim - 1, ModuleCol = dim - 1, Kind = UnwarpPointKind.OuterCorner, Label = "Advanced_CornerBottomRight".GetLocalized(), OrderIndex = 2, IdealX = outputSize, IdealY = outputSize },
            new() { ModuleRow = dim - 1, ModuleCol = 0, Kind = UnwarpPointKind.OuterCorner, Label = "Advanced_CornerBottomLeft".GetLocalized(), OrderIndex = 3, IdealX = 0, IdealY = outputSize },
        };

        int alignIndex = 1;
        foreach ((int row, int col) in Helpers.QrAlignmentPatternHelper.GetAlignmentPatternCenters(version))
        {
            (double idealX, double idealY) = Helpers.QrAlignmentPatternHelper.GetIdealPixelCoord(row, col, version, outputSize);
            pts.Add(new UnwarpControlPoint
            {
                ModuleRow = row,
                ModuleCol = col,
                Kind = UnwarpPointKind.AlignmentPattern,
                Label = "Advanced_AlignmentMarker".FormatLocalized(alignIndex++),
                OrderIndex = pts.Count,
                IdealX = idealX,
                IdealY = idealY,
            });
        }

        UnwarpControlPoints = pts;
        RefreshUnwarpProperties();
    }

    private void RefreshUnwarpProperties()
    {
        OnPropertyChanged(nameof(UnwarpControlPoints));
        OnPropertyChanged(nameof(NextUnwarpPoint));
        OnPropertyChanged(nameof(CurrentUnwarpInstruction));
        OnPropertyChanged(nameof(PlacedCount));
        OnPropertyChanged(nameof(TotalPoints));
        OnPropertyChanged(nameof(IsUnwarpComplete));
        OnPropertyChanged(nameof(AllCornersPlaced));
        OnPropertyChanged(nameof(IsNextUnwarpPointAlignment));
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(UnwarpPointSummary));
        ApplyUnwarpCommand.NotifyCanExecuteChanged();
    }

    private static List<(System.Drawing.Point src, System.Drawing.PointF dst)> BuildControlPointList(
        List<UnwarpControlPoint> points, int version, int outputSize)
    {
        var result = new List<(System.Drawing.Point, System.Drawing.PointF)>();

        var corners = points.Where(p => p.Kind == UnwarpPointKind.OuterCorner)
                            .OrderBy(p => p.OrderIndex)
                            .ToList();
        if (corners.Count != 4 || corners.Any(c => !c.PlacedImagePoint.HasValue))
            return result;

        Point tl = corners[0].PlacedImagePoint!.Value;
        Point tr = corners[1].PlacedImagePoint!.Value;
        Point br = corners[2].PlacedImagePoint!.Value;
        Point bl = corners[3].PlacedImagePoint!.Value;

        result.Add((tl, new(0, 0)));
        result.Add((tr, new(outputSize, 0)));
        result.Add((br, new(outputSize, outputSize)));
        result.Add((bl, new(0, outputSize)));

        // Auto-add the three finder-pattern centers to strengthen the polynomial fit.
        int dim = Helpers.QrAlignmentPatternHelper.GetDimension(version);
        (int Row, int Col)[] finderCenters = [(3, 3), (3, dim - 4), (dim - 4, 3)];
        foreach ((int fr, int fc) in finderCenters)
        {
            PointF src = Helpers.QrAlignmentPatternHelper.EstimateImagePosition(tl, tr, bl, br, fr, fc, version);
            (double idealX, double idealY) = Helpers.QrAlignmentPatternHelper.GetIdealPixelCoord(fr, fc, version, outputSize);
            result.Add((System.Drawing.Point.Round(src), new((float)idealX, (float)idealY)));
        }

        // Alignment patterns: use the user-placed point if available, otherwise bilinear estimate.
        // Always recompute ideal coords from module position so they stay in sync with outputSize.
        foreach (UnwarpControlPoint? pt in points.Where(p => p.Kind == UnwarpPointKind.AlignmentPattern && p.IsPlacedOrEstimated))
        {
            System.Drawing.Point src = pt.PlacedImagePoint.HasValue
                ? pt.PlacedImagePoint.Value
                : System.Drawing.Point.Round(Helpers.QrAlignmentPatternHelper.EstimateImagePosition(tl, tr, bl, br, pt.ModuleRow, pt.ModuleCol, version));

            (double idealX, double idealY) = Helpers.QrAlignmentPatternHelper.GetIdealPixelCoord(pt.ModuleRow, pt.ModuleCol, version, outputSize);
            result.Add((src, new((float)idealX, (float)idealY)));
        }

        return result;
    }

    private void ClearPerspectiveSelection()
    {
        TopLeftCorner = null;
        TopRightCorner = null;
        BottomRightCorner = null;
        BottomLeftCorner = null;

        PerspectiveCornersClearedRequested?.Invoke(this, EventArgs.Empty);
    }

    public void SetCutOutRegion(Point start, Point end)
    {
        CutOutStartPoint = start;
        CutOutEndPoint = end;
        OnPropertyChanged(nameof(HasCutOutSelection));
        PerformCutOutCommand.NotifyCanExecuteChanged();
    }

    private void ClearCutOutSelectionInternal()
    {
        CutOutStartPoint = null;
        CutOutEndPoint = null;
        OnPropertyChanged(nameof(HasCutOutSelection));
        PerformCutOutCommand.NotifyCanExecuteChanged();
        CutOutSelectionClearedRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ClearCutOutSelection() => ClearCutOutSelectionInternal();

    [RelayCommand(CanExecute = nameof(HasCutOutSelection))]
    private void PerformCutOut()
    {
        if (baselineImage == null || CutOutStartPoint == null || CutOutEndPoint == null)
            return;

        int x = Math.Min(CutOutStartPoint.Value.X, CutOutEndPoint.Value.X);
        int y = Math.Min(CutOutStartPoint.Value.Y, CutOutEndPoint.Value.Y);
        int width = Math.Abs(CutOutEndPoint.Value.X - CutOutStartPoint.Value.X);
        int height = Math.Abs(CutOutEndPoint.Value.Y - CutOutStartPoint.Value.Y);

        if (width < 5 || height < 5)
            return;

        x = Math.Clamp(x, 0, (int)baselineImage.Width - 1);
        y = Math.Clamp(y, 0, (int)baselineImage.Height - 1);
        width = Math.Clamp(width, 1, (int)baselineImage.Width - x);
        height = Math.Clamp(height, 1, (int)baselineImage.Height - y);

        MagickImage cropped = Helpers.ImageProcessingHelper.CropRegion(baselineImage, x, y, width, height);
        RegionCutOut?.Invoke(this, cropped);
        CloseActiveWorkflow();
    }

    public void SetOriginalImage(MagickImage image)
    {
        // Ensure EXIF orientation is applied to avoid coordinate misalignment
        var orientedImage = (MagickImage)image.Clone();
        orientedImage.AutoOrient();

        trueOriginalImage = orientedImage;
        baselineImage = (MagickImage)orientedImage.Clone();
        processedImage = (MagickImage)orientedImage.Clone();

        System.Diagnostics.Debug.WriteLine($"AdvancedToolsViewModel: Set original image");
        System.Diagnostics.Debug.WriteLine($"  Dimensions: {orientedImage.Width}x{orientedImage.Height}");
        System.Diagnostics.Debug.WriteLine($"  AutoOrient applied to ensure correct rotation");
    }

    [RelayCommand]
    private void ResetAllSettings()
    {
        ActiveWorkflow = AdvancedToolWorkflow.None;
        IsGrayscaleEnabled = false;
        IsInvertEnabled = false;
        ContrastValue = 0.0;
        BlackPointLevel = 0.0;
        WhitePointLevel = 100.0;
        BorderPercent = 0.0;
        IsPerspectiveCorrectionMode = false;
        IsCutOutRegionMode = false;
        BorderPixels = 20;
        SelectedBlackPointColor = null;
        SelectedWhitePointColor = null;
        IsEyedropperBlackMode = false;
        IsEyedropperWhiteMode = false;
        InitializeUnwarpPoints();
        UnwarpPointsClearedRequested?.Invoke(this, EventArgs.Empty);

        // Notify property changes for computed properties
        OnPropertyChanged(nameof(CurrentCornerInstruction));
        OnPropertyChanged(nameof(CurrentCornerNumber));
        OnPropertyChanged(nameof(IsCornerSelectionComplete));
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(IsAnyToolActive));

        if (trueOriginalImage != null)
        {
            try
            {
                // Reset All reverts the baseline back to the true original
                baselineImage = (MagickImage)trueOriginalImage.Clone();
                processedImage = (MagickImage)trueOriginalImage.Clone();

                _undoStack.Clear();
                _redoStack.Clear();
                UndoCommand.NotifyCanExecuteChanged();
                RedoCommand.NotifyCanExecuteChanged();

                ImageProcessed?.Invoke(this, processedImage);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error processing image on reset: {ex.Message}");
            }
        }
    }

    [RelayCommand]
    private async Task ApplyProcessingAsync()
    {
        if (baselineImage == null)
            return;

        CrashReporting.AddAction("Applying advanced tools");
        IsProcessing = true;

        try
        {
            // Capture current settings before they are reset
            bool grayscale = IsGrayscaleEnabled;
            bool invert = IsInvertEnabled;
            double contrast = ContrastValue;
            MagickColor? blackColor = SelectedBlackPointColor;
            MagickColor? whiteColor = SelectedWhitePointColor;
            double blackLevel = BlackPointLevel;
            double whiteLevel = WhitePointLevel;
            bool doPerspective = IsPerspectiveCorrectionMode && AllCornersSet();
            Point? tl = TopLeftCorner;
            Point? tr = TopRightCorner;
            Point? br = BottomRightCorner;
            Point? bl = BottomLeftCorner;
            int border = BorderPixels;
            double borderPercent = BorderPercent;

            // Perform image processing on a background thread.
            // Apply only the current pending changes on top of the baseline.
            await Task.Run(() =>
            {
                MagickImage tempProcessedImage = (MagickImage)baselineImage.Clone();

                if (grayscale)
                {
                    tempProcessedImage = Helpers.ImageProcessingHelper.ApplyGrayscale(tempProcessedImage);
                }

                if (invert)
                {
                    tempProcessedImage = Helpers.ImageProcessingHelper.InvertColors(tempProcessedImage);
                }

                if (Math.Abs(contrast) > 0.01)
                {
                    tempProcessedImage = Helpers.ImageProcessingHelper.AdjustContrast(tempProcessedImage, contrast);
                }

                if (blackColor != null)
                {
                    tempProcessedImage = Helpers.ImageProcessingHelper.SetBlackPoint(tempProcessedImage, blackColor);
                }

                if (whiteColor != null)
                {
                    tempProcessedImage = Helpers.ImageProcessingHelper.SetWhitePoint(tempProcessedImage, whiteColor);
                }

                if (Math.Abs(blackLevel) > 0.01 || Math.Abs(whiteLevel - 100.0) > 0.01)
                {
                    tempProcessedImage = Helpers.ImageProcessingHelper.AdjustLevels(tempProcessedImage, blackLevel, whiteLevel);
                }

                if (doPerspective)
                {
                    try
                    {
                        tempProcessedImage = Helpers.ImageProcessingHelper.CorrectPerspectiveDistortion(
                            tempProcessedImage,
                            tl!.Value,
                            tr!.Value,
                            br!.Value,
                            bl!.Value,
                            border);
                    }
                    catch (ArgumentException ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Perspective correction validation failed: {ex.Message}");
                        throw new InvalidOperationException($"Perspective correction failed: {ex.Message}", ex);
                    }
                    catch (InvalidOperationException ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Perspective correction failed: {ex.Message}");
                        throw;
                    }
                }

                if (borderPercent > 0.01)
                {
                    tempProcessedImage = Helpers.ImageProcessingHelper.AddWhiteBorder(tempProcessedImage, borderPercent);
                }

                processedImage = tempProcessedImage;
            });

            // Snapshot the pre-apply baseline so the user can undo this step
            _undoStack.Push((MagickImage)baselineImage.Clone());
            _redoStack.Clear();

            // Advance the baseline so the next Apply builds on this result
            baselineImage = (MagickImage)processedImage!.Clone();

            UndoCommand.NotifyCanExecuteChanged();
            RedoCommand.NotifyCanExecuteChanged();

            // Reset the settings that were just applied so they don't stack
            ResetPendingSettings();

            if (doPerspective)
                CloseActiveWorkflow();

            // Raise event on UI thread
            ImageProcessed?.Invoke(this, processedImage);
        }
        finally
        {
            IsProcessing = false;
        }
    }

    /// <summary>
    /// Resets all tool settings back to defaults after a successful apply,
    /// so they are not re-applied on the next Apply click.
    /// </summary>
    private void ResetPendingSettings()
    {
        IsGrayscaleEnabled = false;
        IsInvertEnabled = false;
        ContrastValue = 0.0;
        BlackPointLevel = 0.0;
        WhitePointLevel = 100.0;
        BorderPercent = 0.0;
        SelectedBlackPointColor = null;
        SelectedWhitePointColor = null;

        // Perspective corners and mode are cleared via the ImageProcessed
        // handler in DecodingPage.xaml.cs, so we don't reset them here
        // to avoid double-clearing.
    }

    [RelayCommand]
    private void ClearPerspectiveCorners() => ClearPerspectiveSelection();

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (HasPendingChanges)
        {
            ResetPendingSettings();
            if (IsUnwarpMode)
            {
                InitializeUnwarpPoints();
                UnwarpPointsClearedRequested?.Invoke(this, EventArgs.Empty);
            }
            ActiveWorkflow = AdvancedToolWorkflow.None;
            if (IsPerspectiveCorrectionMode)
                IsPerspectiveCorrectionMode = false;
            IsEyedropperBlackMode = false;
            IsEyedropperWhiteMode = false;
            IsCutOutRegionMode = false;
            return;
        }

        if (!_undoStack.TryPop(out MagickImage? previous)) return;
        IsProcessing = true;
        _redoStack.Push((MagickImage)baselineImage!.Clone());
        baselineImage = previous;
        processedImage = (MagickImage)previous.Clone();
        ImageProcessed?.Invoke(this, processedImage);
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        IsProcessing = false;
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        if (!_redoStack.TryPop(out MagickImage? next)) return;

        IsProcessing = true;
        _undoStack.Push((MagickImage)baselineImage!.Clone());
        baselineImage = next;
        processedImage = (MagickImage)next.Clone();
        ImageProcessed?.Invoke(this, processedImage);
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        IsProcessing = false;
    }

    public void SetCornerPoint(Point point, int cornerIndex)
    {
        switch (cornerIndex)
        {
            case 0:
                TopLeftCorner = point;
                break;
            case 1:
                TopRightCorner = point;
                break;
            case 2:
                BottomRightCorner = point;
                break;
            case 3:
                BottomLeftCorner = point;
                break;
        }

        // Property changes are now handled by NotifyPropertyChangedFor attributes
        // Don't auto-apply processing - let user click "Apply Changes" button
        // This prevents UI blocking when selecting the 4th corner
    }

    public async void SetColorFromPoint(Point point)
    {
        // Use baseline image for color sampling (reflects cumulative changes)
        MagickImage? imageToSample = baselineImage ?? processedImage;

        if (imageToSample == null)
            return;

        if (point.X < 0 || point.X >= imageToSample.Width || point.Y < 0 || point.Y >= imageToSample.Height)
            return;

        IPixelCollection<ushort> pixels = imageToSample.GetPixels();
        IPixel<ushort> pixel = pixels.GetPixel(point.X, point.Y);
        IMagickColor<ushort>? color = pixel.ToColor();

        if (color is null)
            return;

        if (IsEyedropperBlackMode)
        {
            SelectedBlackPointColor = new MagickColor(color.R, color.G, color.B, color.A);
            IsEyedropperBlackMode = false;
            ActiveWorkflow = AdvancedToolWorkflow.None;
            await ApplyProcessingAsync();
        }
        else if (IsEyedropperWhiteMode)
        {
            SelectedWhitePointColor = new MagickColor(color.R, color.G, color.B, color.A);
            IsEyedropperWhiteMode = false;
            ActiveWorkflow = AdvancedToolWorkflow.None;
            await ApplyProcessingAsync();
        }
    }

    private bool AllCornersSet()
    {
        return TopLeftCorner.HasValue && TopRightCorner.HasValue &&
               BottomRightCorner.HasValue && BottomLeftCorner.HasValue;
    }

    public MagickImage? GetProcessedImage() => processedImage;

    /// <summary>
    /// Clears all state including internal images. Used when the current image is
    /// removed (e.g. the user clicks Clear) so that stale settings and images do
    /// not carry over to the next image.
    /// </summary>
    public void ClearAll()
    {
        ActiveWorkflow = AdvancedToolWorkflow.None;
        IsGrayscaleEnabled = false;
        IsInvertEnabled = false;
        ContrastValue = 0.0;
        BlackPointLevel = 0.0;
        WhitePointLevel = 100.0;
        BorderPercent = 0.0;
        IsPerspectiveCorrectionMode = false;
        IsCutOutRegionMode = false;
        BorderPixels = 20;
        SelectedBlackPointColor = null;
        SelectedWhitePointColor = null;
        IsEyedropperBlackMode = false;
        IsEyedropperWhiteMode = false;
        IsProcessing = false;
        InitializeUnwarpPoints();
        UnwarpPointsClearedRequested?.Invoke(this, EventArgs.Empty);

        trueOriginalImage = null;
        baselineImage = null;
        processedImage = null;

        _undoStack.Clear();
        _redoStack.Clear();
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();

        OnPropertyChanged(nameof(CurrentCornerInstruction));
        OnPropertyChanged(nameof(CurrentCornerNumber));
        OnPropertyChanged(nameof(IsCornerSelectionComplete));
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(IsAnyToolActive));
    }
}
