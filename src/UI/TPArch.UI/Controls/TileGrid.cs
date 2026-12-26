using System;
using System.Windows;
using System.Windows.Controls.Primitives;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Lưới ô của tab (ADR-0028, 0035): như UniformGrid nhưng số cột tự theo bề ngang palette — mỗi cột ít nhất <see cref="MinColumnWidth"/>, tối đa <see cref="MaxColumns"/>.
    /// Palette hẹp (mặc định 300 px) → 2 cột để chữ trên nút không bị cắt; kéo rộng → 3 cột như demo. XAML: <c>&lt;c:TileGrid Margin="-2.5,0"&gt;…nút Tpa.TabTile…&lt;/c:TileGrid&gt;</c>.
    /// </summary>
    public class TileGrid : UniformGrid
    {
        public static readonly DependencyProperty MinColumnWidthProperty = DependencyProperty.Register(
            nameof(MinColumnWidth), typeof(double), typeof(TileGrid), new FrameworkPropertyMetadata(104d, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public static readonly DependencyProperty MaxColumnsProperty = DependencyProperty.Register(
            nameof(MaxColumns), typeof(int), typeof(TileGrid), new FrameworkPropertyMetadata(3, FrameworkPropertyMetadataOptions.AffectsMeasure));

        /// <summary>Bề ngang tối thiểu của một cột (gồm lề nút), px.</summary>
        public double MinColumnWidth
        {
            get => (double)GetValue(MinColumnWidthProperty);
            set => SetValue(MinColumnWidthProperty, value);
        }

        /// <summary>Số cột tối đa.</summary>
        public int MaxColumns
        {
            get => (int)GetValue(MaxColumnsProperty);
            set => SetValue(MaxColumnsProperty, value);
        }

        /// <summary>Số cột cho một bề ngang (≥ 1, ≤ max).</summary>
        public static int ColumnsFor(double width, double minColumnWidth, int maxColumns)
        {
            int max = Math.Max(1, maxColumns);
            if (double.IsNaN(width) || double.IsInfinity(width) || minColumnWidth <= 0)
            {
                return max;
            }

            return Math.Max(1, Math.Min(max, (int)Math.Floor(width / minColumnWidth)));
        }

        protected override Size MeasureOverride(Size constraint)
        {
            int columns = ColumnsFor(constraint.Width, MinColumnWidth, MaxColumns);
            if (Columns != columns)
            {
                Columns = columns;
            }

            return base.MeasureOverride(constraint);
        }
    }
}
