using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Chuyển động nhẹ (Quy chuẩn UI v2 — C, người dùng chốt 06/11): chỉ để báo "cái gì vừa đổi", 100–150 ms, không chặn thao tác.
    /// Windows tắt hiệu ứng (Settings → Accessibility → Animation effects) hoặc đang Remote Desktop → không chuyển động.
    /// </summary>
    public static class Motion
    {
        public static bool Enabled
        {
            get
            {
                try
                {
                    return SystemParameters.ClientAreaAnimation && !SystemParameters.IsRemoteSession;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>Hiện mờ dần (chuyển tab).</summary>
        public static void FadeIn(UIElement element, int milliseconds = 120)
        {
            if (element is null)
            {
                return;
            }

            if (!Enabled)
            {
                element.BeginAnimation(UIElement.OpacityProperty, null);
                element.Opacity = 1;
                return;
            }

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            element.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        /// <summary>Trượt lên 8 px + hiện mờ dần (thông báo nhỏ mới).</summary>
        public static void SlideUp(FrameworkElement element, int milliseconds = 150)
        {
            if (element is null || !Enabled)
            {
                return;
            }

            var shift = new TranslateTransform(0, 8);
            element.RenderTransform = shift;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = ease });
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = ease });
        }

        /// <summary>
        /// Gắn vào lớp sáng (Opacity = 0 sẵn): giá trị chuyển false → true → <see cref="Flash"/>. XAML: <c>c:Motion.FlashWhen="{Binding Flash}"</c>
        /// (ô layer / vật liệu "vừa gán" — kiểu D 18/12).
        /// </summary>
        public static readonly DependencyProperty FlashWhenProperty = DependencyProperty.RegisterAttached(
            "FlashWhen", typeof(bool), typeof(Motion), new PropertyMetadata(false, (d, e) =>
            {
                if (d is UIElement element && e.NewValue is true)
                {
                    Flash(element);
                }
            }));

        public static bool GetFlashWhen(DependencyObject element) => (bool)element.GetValue(FlashWhenProperty);

        public static void SetFlashWhen(DependencyObject element, bool value) => element.SetValue(FlashWhenProperty, value);

        /// <summary>Sáng rồi mờ dần (~1,5 s) — báo "vừa đổi xong ở đây". Tắt hiệu ứng → hiện đứng yên ~1 s rồi tắt hẳn (không chuyển động).</summary>
        public static void Flash(UIElement element)
        {
            if (element is null)
            {
                return;
            }

            var keys = new DoubleAnimationUsingKeyFrames();
            if (Enabled)
            {
                keys.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                keys.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(600))));
                keys.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1500))));
            }
            else
            {
                keys.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                keys.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1000))));
            }

            element.BeginAnimation(UIElement.OpacityProperty, keys);
        }
    }
}
