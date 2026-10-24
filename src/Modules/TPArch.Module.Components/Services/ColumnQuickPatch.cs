using System;
using System.Collections.Generic;
using TPArch.Core.Components;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Một thay đổi từ mini panel cột (R3a) — chỉ trường khác null / true được áp. Lệnh TPA_COLUMN_QUICKEDIT áp cho MỌI cột đang chọn
    /// (một bước UNDO).
    /// </summary>
    public sealed class ColumnQuickPatch
    {
        public string? TypeId { get; set; }

        /// <summary>Góc tuyệt đối (độ).</summary>
        public double? AngleDegrees { get; set; }

        /// <summary>Xoay thêm 90° quanh tâm.</summary>
        public bool Rotate90 { get; set; }

        /// <summary>true = cao theo tầng; false = cao nhập tay (<see cref="Height"/>).</summary>
        public bool? HeightByLevel { get; set; }

        public double? Height { get; set; }

        public bool Delete { get; set; }

        /// <summary>Áp lên một cột. <paramref name="level"/> = tầng của cột (để tính lại cao khi chuyển về "theo tầng").</summary>
        internal void ApplyTo(Column column, IReadOnlyList<ColumnType> types, LevelSpan? level)
        {
            if (TypeId != null && ColumnRules.Find(types, TypeId) is ColumnType type)
            {
                ColumnRules.ApplyTo(type, column);
            }

            if (AngleDegrees.HasValue)
            {
                column.Rotation = ColumnRules.NormalizeAngle(AngleDegrees.Value * Math.PI / 180);
            }

            if (Rotate90)
            {
                column.Rotation = ColumnRules.NormalizeAngle(column.Rotation + (Math.PI / 2));
            }

            if (HeightByLevel.HasValue)
            {
                column.HeightByLevel = HeightByLevel.Value;
            }

            if (Height.HasValue && Height.Value > 0)
            {
                column.HeightByLevel = false;
                column.Height = Height.Value;
            }

            if (column.HeightByLevel && level != null)
            {
                ColumnRules.ApplyLevel(column, level.Id, level.Bottom, level.Top);
            }
        }
    }
}
