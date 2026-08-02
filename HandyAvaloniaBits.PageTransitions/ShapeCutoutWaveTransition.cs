using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HandyAvaloniaBits.PageTransitions.Models;
using HandyAvaloniaBits.PageTransitions.Models.ShapeCutout.Implementations;
using HandyAvaloniaBits.PageTransitions.Models.ShapeCutout.Lerp.Factory.GridShapeCutoutLerp.Abstract;
using HandyAvaloniaBits.PageTransitions.Models.ShapeCutout.Lerp.Factory.GridShapeCutoutLerp.Implementations;
using System.Diagnostics;

namespace HandyAvaloniaBits.PageTransitions;

public sealed class ShapeCutoutWaveTransition : IPageTransition
{
    public Geometry Shape { get; init; } = new EllipseGeometry { RadiusX = 2, RadiusY = 2 };


    public TimeSpan TransitionDuration { get; init; } = TimeSpan.FromSeconds(1);
    public uint TargetFPS { get; init; } = 100;
    public double CutoutFillRatio { get; init; } = .25;

    public Easing Easing { get; init; } = Easing.Parse("0,0 1,1");

    private int TotalFrames => int.CreateTruncating(TransitionDuration.TotalSeconds * TargetFPS);
    public int CutoutFillFrames => int.CreateTruncating(CutoutFillRatio * TotalFrames);

    public Rect DestinationRect { get; init; } = new(new(200, 200));

    public Corner TransitionFrom { get; init; } = Corner.BottomRight;

    public TimeSpan? MidwayDelay { get; init; }

    public bool WaveRotate { get; init; } = true;


    public async Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken = default)
    {
        if ((from?.GetVisualParent(), to?.GetVisualParent()) is not (Panel fromParent, Panel toParent))
            return;
        //if ((from, to) is not (Visual, Visual))
        //    return;

        StartDummyAnimation(from, cancellationToken);


        var topLevel = TopLevel.GetTopLevel(from)!;

        //using var rtb = new RenderTargetBitmap(PixelSize.FromSize(to.Bounds.Size, 1));
        //var opacityMask = new ImageBrush(rtb)
        //{
        //    Stretch = Stretch.Fill,
        //    SourceRect = new(0, 0, 1, 1, RelativeUnit.Relative)
        //};

        //var toOpacityMask = to.OpacityMask;
        //from.OpacityMask = opacityMask;
        //to.OpacityMask = opacityMask;

        //var gridFrom = new GridShapeCutoutGrid
        //{
        //    WindowBounds = to.Bounds,
        //    DestinationRect = DestinationRect,
        //    Corner = TransitionFrom,
        //    Shape = Shape,
        //    TotalFrames = TotalFrames,
        //    FillCutoutFrames = CutoutFillFrames,
        //    RotateAngleRad = WaveRotate ? Math.Tau : 0
        //};

        from.IsVisible = true;
        to.IsVisible = false;

        await AnimateFrom(/*gridFrom, rtb,*/topLevel, fromParent, toParent, cancellationToken);


        if (MidwayDelay is not null)
            await Task.Delay(MidwayDelay.Value, cancellationToken);


        //var gridTo = new GridShapeCutoutGrid
        //{
        //    WindowBounds = to.Bounds,
        //    DestinationRect = DestinationRect,
        //    Corner = TransitionFrom,
        //    Shape = Shape,
        //    TotalFrames = TotalFrames,
        //    FillCutoutFrames = CutoutFillFrames,
        //    RotateAngleRad = WaveRotate ? -Math.Tau : 0
        //};

        from.IsVisible = false;
        to.IsVisible = true;

        await AnimateTo(/*gridTo, rtb,*/ topLevel, fromParent, toParent, cancellationToken);


        //to.OpacityMask = toOpacityMask;
    }

    /// <summary>
    /// Avalonia's renderer doesn't render the opacity mask correctly as the drawing context updates.<br/>
    /// Invalidating the layout/render nor requesting animation frames from the top level doesn't force any updates.<br/>
    /// A dummy animation forces the renderer to do work as a workaround.
    /// </summary>
    private void StartDummyAnimation(Visual on, CancellationToken cancellationToken = default)
    {
        var dummy = new Animation
        {
            Duration = TransitionDuration * 2,
            Children =
            {
                new KeyFrame()
                {
                    Setters =
                    {
                        new Setter
                        {
                            Property = Visual.OpacityProperty,
                            Value = 1
                        }
                    },
                    Cue = new Cue(0)
                },
                new KeyFrame()
                {
                    Setters =
                    {
                        new Setter
                        {
                            Property = Visual.OpacityProperty,
                            Value = .999
                        }
                    },
                    Cue = new Cue(1)
                }
            }
        };

        Dispatcher.UIThread.Post(async () => await dummy.RunAsync(on, cancellationToken));
    }

    private async Task AnimateFrom(/*GridShapeCutoutGrid grid, RenderTargetBitmap rtb, */TopLevel topLevel, Panel from, Panel to, CancellationToken cancellationToken = default)
    {
        using var rtbFrom = new RenderTargetBitmap(PixelSize.FromSize(to.Bounds.Size, 1));
        var opacityMaskFrom = new ImageBrush(rtbFrom)
        {
            Stretch = Stretch.Fill,
            SourceRect = new(0, 0, 1, 1, RelativeUnit.Relative)
        };


        var parentFromOpacityMask = from.OpacityMask;
        from.OpacityMask = opacityMaskFrom;


        var gridFrom = new GridShapeCutoutGrid
        {
            WindowBounds = to.Bounds,
            DestinationRect = DestinationRect,
            Corner = TransitionFrom,
            Shape = Shape,
            TotalFrames = TotalFrames,
            FillCutoutFrames = CutoutFillFrames,
            RotateAngleRad = WaveRotate ? Math.Tau : 0
        };


        TimeSpan initial;
        var tcs = new TaskCompletionSource();
        using var cancelCallback = cancellationToken.Register(tcs.SetResult);

        void NextFrame(TimeSpan t)
        {
            var elapsed = t - initial;
            var progress = 1 - (elapsed.TotalSeconds / TransitionDuration.TotalSeconds);
            var eased = Easing.Ease(progress);

            using (var dc = rtbFrom.CreateDrawingContext(true))
                gridFrom.Update(in eased, in dc);


            if (progress >= 0)
                topLevel.RequestAnimationFrame(NextFrame);
            else
                tcs.TrySetResult();
        }

        topLevel.RequestAnimationFrame(t =>
        {
            initial = t;
            NextFrame(t);
        });
        await tcs.Task;
    }

    private async Task AnimateTo(/*GridShapeCutoutGrid grid, RenderTargetBitmap rtb,*/TopLevel topLevel, Panel from, Panel to, CancellationToken cancellationToken = default)
    {
        using var rtbTo = new RenderTargetBitmap(PixelSize.FromSize(to.Bounds.Size, 1));
        var opacityMaskTo = new ImageBrush(rtbTo)
        {
            Stretch = Stretch.Fill,
            SourceRect = new RelativeRect(0, 0, 1, 1, RelativeUnit.Relative)
        };


        var parentOpacityMask = to.OpacityMask;
        to.OpacityMask = opacityMaskTo;


        var gridTo = new GridShapeCutoutGrid
        {
            WindowBounds = to.Bounds,
            DestinationRect = DestinationRect,
            Corner = TransitionFrom,
            Shape = Shape,
            TotalFrames = TotalFrames,
            FillCutoutFrames = CutoutFillFrames,
            RotateAngleRad = WaveRotate ? -Math.Tau : 0
        };

        TimeSpan initial;
        var tcs = new TaskCompletionSource();
        using var cancelCallback = cancellationToken.Register(tcs.SetResult);

        void NextFrame(TimeSpan t)
        {
            var elapsed = t - initial;
            var progress = elapsed.TotalSeconds / TransitionDuration.TotalSeconds;
            var eased = Easing.Ease(progress);

            using (var dc = rtbTo.CreateDrawingContext(true))
                gridTo.Update(in eased, in dc);


            if (progress <= 1)
                topLevel.RequestAnimationFrame(NextFrame);
            else
                tcs.TrySetResult();
        }

        topLevel.RequestAnimationFrame(t =>
        {
            initial = t;
            NextFrame(t);
        });
        await tcs.Task;
    }

    private sealed class GridShapeCutoutGrid
    {
        private System.Drawing.Point? sizeInCutouts;

        public required Geometry Shape { get; init; }

        public required Rect WindowBounds { get; init; }
        public required Rect DestinationRect { get; init; }

        public required Corner Corner { get; init; }

        public required int TotalFrames { get; init; }
        public required int FillCutoutFrames { get; init; }

        public double RotateAngleRad { get; init; } = 0;


        public System.Drawing.Point SizeInCutouts => sizeInCutouts ??= new(
            (int)Math.Ceiling(WindowBounds.Width / DestinationRect.Width),
            (int)Math.Ceiling(WindowBounds.Height / DestinationRect.Height));

        public AbstractGridShapeCutoutLerpFactory Factory => field ??= Corner switch
        {
            Corner.TopLeft => new TopLeftGridShapeCutoutLerpFactory
            {
                WindowBounds = WindowBounds,
                DestinationRect = DestinationRect,
                TotalFrames = TotalFrames,
                FillCutoutFrames = FillCutoutFrames,
                SumOfGridDimensions = SizeInCutouts.X + SizeInCutouts.Y,
                RotateAngleRad = RotateAngleRad
            },
            Corner.TopRight => new TopRightGridShapeCutoutLerpFactory
            {
                WindowBounds = WindowBounds,
                DestinationRect = DestinationRect,
                TotalFrames = TotalFrames,
                FillCutoutFrames = FillCutoutFrames,
                SumOfGridDimensions = SizeInCutouts.X + SizeInCutouts.Y,
                RotateAngleRad = RotateAngleRad
            },
            Corner.BottomLeft => new BottomLeftGridShapeCutoutLerpFactory
            {
                WindowBounds = WindowBounds,
                DestinationRect = DestinationRect,
                TotalFrames = TotalFrames,
                FillCutoutFrames = FillCutoutFrames,
                SumOfGridDimensions = SizeInCutouts.X + SizeInCutouts.Y,
                RotateAngleRad = RotateAngleRad
            },
            Corner.BottomRight => new BottomRightGridShapeCutoutLerpFactory
            {
                WindowBounds = WindowBounds,
                DestinationRect = DestinationRect,
                TotalFrames = TotalFrames,
                FillCutoutFrames = FillCutoutFrames,
                SumOfGridDimensions = SizeInCutouts.X + SizeInCutouts.Y,
                RotateAngleRad = RotateAngleRad
            },
            _ => throw new UnreachableException()
        };


        private IEnumerable<GridShapeCutout> Cutouts => field ??=
            Enumerable.Range(0, SizeInCutouts.X)
                .SelectMany(x => Enumerable.Range(0, SizeInCutouts.Y).Select(y => new Point(x, y)))
                .Select(relativePoint =>
                {
                    var lerpFunc = Factory.Create(in relativePoint);
                    return GridShapeCutout.Create(Shape, lerpFunc);
                });

        public void Update(in double t, in DrawingContext dc)
        {
            foreach (var cutout in Cutouts)
                cutout.Update(in t, in dc);
        }
    }
}
