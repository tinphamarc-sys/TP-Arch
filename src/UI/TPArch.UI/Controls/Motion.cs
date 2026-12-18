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
    }
}
