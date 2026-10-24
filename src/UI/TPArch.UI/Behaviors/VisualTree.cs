using System.Windows;
using System.Windows.Media;

namespace TPArch.UI.Behaviors
{
    internal static class VisualTree
    {
        /// <summary>Tìm phần tử cha gần nhất kiểu <typeparamref name="T"/> (đi qua cả cây logic khi gặp Run, Hyperlink...).</summary>
        public static T? FindAncestor<T>(DependencyObject? element, DependencyObject? stopAt = null)
            where T : DependencyObject
        {
            while (element != null && !ReferenceEquals(element, stopAt))
            {
                if (element is T found)
                {
                    return found;
                }

                element = element is Visual || element is System.Windows.Media.Media3D.Visual3D
                    ? VisualTreeHelper.GetParent(element)
                    : LogicalTreeHelper.GetParent(element);
            }

            return null;
        }

        public static T? FindDescendant<T>(DependencyObject? root)
            where T : DependencyObject
        {
            if (root is null)
            {
                return null;
            }

            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is T found)
                {
                    return found;
                }

                T? deeper = FindDescendant<T>(child);
                if (deeper != null)
                {
                    return deeper;
                }
            }

            return null;
        }
    }
}
