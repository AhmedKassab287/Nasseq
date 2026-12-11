using System;
using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace WinUI.Controls;

/// <summary>
/// GPU-accelerated Microsoft.UI.Composition motion helpers using crisp, snappy spring physics
/// and fluid cubic-bezier curves for water-like glassmorphism transitions.
/// </summary>
internal static class MotionHelper
{
    public static void EnableCenterScale(FrameworkElement element)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        UpdateCenterPoint(element);
        element.SizeChanged += (_, _) => UpdateCenterPoint(element);
    }

    public static void AttachHoverLift(FrameworkElement element, float hoverScale = 1.035f, float liftY = -3f) =>
        AttachLiquidHover(element, hoverScale, liftY);

    public static void AttachLiquidHover(FrameworkElement element, float hoverScale = 1.045f, float liftY = -2.5f)
    {
        EnableCenterScale(element);

        element.PointerEntered += (_, _) => SpringTransform(element, hoverScale, liftY, damping: 0.65f, periodMs: 38);
        element.PointerExited += (_, _) => SpringTransform(element, 1f, 0f, damping: 0.72f, periodMs: 36);
        element.PointerCanceled += (_, _) => SpringTransform(element, 1f, 0f, damping: 0.75f, periodMs: 32);
        element.PointerCaptureLost += (_, _) => SpringTransform(element, 1f, 0f, damping: 0.75f, periodMs: 32);
        element.PointerPressed += (_, _) => SpringTransform(element, 0.95f, 0f, damping: 0.78f, periodMs: 28);
        element.PointerReleased += (_, _) => SpringTransform(element, hoverScale, liftY, damping: 0.62f, periodMs: 38);
    }

    public static void AnimateLiquidDroplet(FrameworkElement element, float targetScale, float damping = 0.62f, int periodMs = 34)
    {
        EnableCenterScale(element);
        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        Compositor compositor = visual.Compositor;

        var spring = compositor.CreateSpringVector3Animation();
        spring.DampingRatio = damping;
        spring.Period = TimeSpan.FromMilliseconds(periodMs);
        spring.FinalValue = new Vector3(targetScale, targetScale, 1f);
        visual.StartAnimation("Scale", spring);
    }

    public static void GlideOffsetSpring(FrameworkElement element, double targetX, double targetY)
    {
        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        Compositor compositor = visual.Compositor;

        var spring = compositor.CreateSpringVector3Animation();
        spring.DampingRatio = 0.68f;
        spring.Period = TimeSpan.FromMilliseconds(32);
        spring.FinalValue = new Vector3((float)targetX, (float)targetY, 0f);
        visual.StartAnimation("Offset", spring);
    }

    public static void PlayWaterRipple(FrameworkElement rippleRing)
    {
        UpdateCenterPoint(rippleRing);
        Visual visual = ElementCompositionPreview.GetElementVisual(rippleRing);
        Compositor compositor = visual.Compositor;
        var easeOut = compositor.CreateCubicBezierEasingFunction(new Vector2(0.14f, 0.86f), new Vector2(0.24f, 1f));
        TimeSpan duration = TimeSpan.FromMilliseconds(320);

        var scale = compositor.CreateVector3KeyFrameAnimation();
        scale.InsertKeyFrame(0f, new Vector3(0.70f, 0.70f, 1f));
        scale.InsertKeyFrame(1f, new Vector3(1.65f, 1.65f, 1f), easeOut);
        scale.Duration = duration;

        var opacity = compositor.CreateScalarKeyFrameAnimation();
        opacity.InsertKeyFrame(0f, 0.72f);
        opacity.InsertKeyFrame(1f, 0f, easeOut);
        opacity.Duration = duration;

        visual.StartAnimation("Scale", scale);
        visual.StartAnimation("Opacity", opacity);
    }

    public static void AnimateLiquidReveal(FrameworkElement element, float fromY = 8f, int durationMs = 170)
    {
        EnableCenterScale(element);
        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        Compositor compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));
        TimeSpan duration = TimeSpan.FromMilliseconds(durationMs);

        var opacity = compositor.CreateScalarKeyFrameAnimation();
        opacity.InsertKeyFrame(0f, 0.25f);
        opacity.InsertKeyFrame(1f, 1f, ease);
        opacity.Duration = duration;

        var translate = compositor.CreateVector3KeyFrameAnimation();
        translate.InsertKeyFrame(0f, new Vector3(0f, fromY, 0f));
        translate.InsertKeyFrame(1f, Vector3.Zero, ease);
        translate.Duration = duration;

        visual.StartAnimation("Opacity", opacity);
        visual.StartAnimation("Translation", translate);
    }

    public static void AnimateEntrance(FrameworkElement element, float fromOffsetY = 14f, int durationMs = 200)
    {
        EnableCenterScale(element);
        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        Compositor compositor = visual.Compositor;
        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1f), new Vector2(0.3f, 1f));

        var opacity = compositor.CreateScalarKeyFrameAnimation();
        opacity.InsertKeyFrame(0f, 0f);
        opacity.InsertKeyFrame(1f, 1f, ease);
        opacity.Duration = TimeSpan.FromMilliseconds(durationMs);

        var translate = compositor.CreateVector3KeyFrameAnimation();
        translate.InsertKeyFrame(0f, new Vector3(0f, fromOffsetY, 0f));
        translate.InsertKeyFrame(1f, Vector3.Zero, ease);
        translate.Duration = TimeSpan.FromMilliseconds(durationMs);

        visual.StartAnimation("Opacity", opacity);
        visual.StartAnimation("Translation", translate);
    }

    public static void StartAmbientDrift(FrameworkElement orb, float dx, float dy, double durationSeconds)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(orb, true);
        Visual visual = ElementCompositionPreview.GetElementVisual(orb);
        Compositor compositor = visual.Compositor;

        var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.45f, 0.05f), new Vector2(0.55f, 0.95f));
        var anim = compositor.CreateVector3KeyFrameAnimation();
        anim.InsertKeyFrame(0f, Vector3.Zero);
        anim.InsertKeyFrame(0.5f, new Vector3(dx, dy, 0f), ease);
        anim.InsertKeyFrame(1f, Vector3.Zero, ease);
        anim.Duration = TimeSpan.FromSeconds(durationSeconds);
        anim.IterationBehavior = AnimationIterationBehavior.Forever;

        visual.StartAnimation("Translation", anim);
    }

    private static void SpringTransform(FrameworkElement element, float scale, float offsetY, float damping, int periodMs)
    {
        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        Compositor compositor = visual.Compositor;

        var scaleSpring = compositor.CreateSpringVector3Animation();
        scaleSpring.DampingRatio = damping;
        scaleSpring.Period = TimeSpan.FromMilliseconds(periodMs);
        scaleSpring.FinalValue = new Vector3(scale, scale, 1f);

        var moveSpring = compositor.CreateSpringVector3Animation();
        moveSpring.DampingRatio = Math.Min(0.88f, damping + 0.1f);
        moveSpring.Period = TimeSpan.FromMilliseconds(periodMs);
        moveSpring.FinalValue = new Vector3(0f, offsetY, 0f);

        visual.StartAnimation("Scale", scaleSpring);
        visual.StartAnimation("Translation", moveSpring);
    }

    private static void UpdateCenterPoint(FrameworkElement element)
    {
        Visual visual = ElementCompositionPreview.GetElementVisual(element);
        visual.CenterPoint = new Vector3((float)element.ActualWidth / 2f, (float)element.ActualHeight / 2f, 0f);
    }
}
