using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BattleShipApp.Animation
{
    // Reusable WPF animations that return a Task so callers can await them.
    internal static class UiAnimations
    {
        public static Task FadeAsync(UIElement element, Visibility target, double seconds = 0.5)
        {
            var tcs = new TaskCompletionSource<bool>();

            if (target == Visibility.Visible)
            {
                if (element.Visibility == Visibility.Visible && element.Opacity == 1)
                    return Task.CompletedTask;

                element.Opacity = 0;
                element.Visibility = Visibility.Visible;
                var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(seconds));
                fadeIn.Completed += (_, _) => tcs.SetResult(true);
                element.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            }
            else
            {
                if (element.Visibility != Visibility.Visible)
                {
                    element.Visibility = target;
                    return Task.CompletedTask;
                }

                var fadeOut = new DoubleAnimation(element.Opacity, 0, TimeSpan.FromSeconds(seconds));
                fadeOut.Completed += (_, _) =>
                {
                    element.Visibility = target;
                    tcs.SetResult(true);
                };
                element.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            }
            return tcs.Task;
        }

        // Pops a ScaleTransform from `from` back to 1.
        public static void Pop(ScaleTransform scale, double from, double seconds, IEasingFunction easing)
        {
            var x = new DoubleAnimation(from, 1.0, TimeSpan.FromSeconds(seconds)) { EasingFunction = easing };
            var y = new DoubleAnimation(from, 1.0, TimeSpan.FromSeconds(seconds)) { EasingFunction = easing };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, x);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, y);
        }

        // Shows `overlay` centred on the screen, holds it, then shrinks it into `target`. The overlay's RenderTransform
        // must be a TransformGroup of [ScaleTransform, TranslateTransform]. `screenCentre` is the overlay's resting centre.
        public static async Task FlyIntoAsync(FrameworkElement overlay, ScaleTransform scale, TranslateTransform move,
                                              FrameworkElement target, Point screenCentre, double overlaySize)
        {
            scale.ScaleX = scale.ScaleY = 1;
            move.X = move.Y = 0;
            overlay.Visibility = Visibility.Visible;
            overlay.UpdateLayout();

            Point targetCentre = target.TransformToAncestor((Visual)overlay.Parent)
                .Transform(new Point(target.ActualWidth / 2, target.ActualHeight / 2));
            double targetScale = Math.Min(target.ActualWidth, target.ActualHeight) / overlaySize;

            TimeSpan hold = TimeSpan.FromSeconds(0.6);
            TimeSpan total = hold + TimeSpan.FromSeconds(0.8);

            var storyboard = new Storyboard();
            void Add(string path, double to)
            {
                var anim = new DoubleAnimationUsingKeyFrames();
                anim.KeyFrames.Add(new LinearDoubleKeyFrame(path.Contains("Scale") ? 1.0 : 0, KeyTime.FromTimeSpan(hold)));
                anim.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(total), new CubicEase { EasingMode = EasingMode.EaseInOut }));
                Storyboard.SetTarget(anim, overlay);
                Storyboard.SetTargetProperty(anim, new PropertyPath(path));
                storyboard.Children.Add(anim);
            }
            Add("RenderTransform.Children[0].ScaleX", targetScale);
            Add("RenderTransform.Children[0].ScaleY", targetScale);
            Add("RenderTransform.Children[1].X", targetCentre.X - screenCentre.X);
            Add("RenderTransform.Children[1].Y", targetCentre.Y - screenCentre.Y);

            var tcs = new TaskCompletionSource<bool>();
            storyboard.Completed += (_, _) =>
            {
                overlay.Visibility = Visibility.Collapsed;
                tcs.SetResult(true);
            };
            storyboard.Begin();
            await tcs.Task;
        }
    }
}
