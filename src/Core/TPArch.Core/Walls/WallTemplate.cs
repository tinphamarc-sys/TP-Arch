using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Bộ thông số trên tab Shop Tường (nhóm 1 "Thông số tường" + nhóm 2 "Trát tường").
    /// Lệnh vẽ tạo tường từ template; "Chọn tường Sửa" nạp tường vào template; "Cập nhật" áp template vào tường.
    /// </summary>
    public sealed class WallTemplate
    {
        public string Name { get; set; } = "T";

        /// <summary>Kiểu tường đang chọn (R2a); rỗng = không gắn kiểu.</summary>
        public string TypeId { get; set; } = string.Empty;

        public string MaterialId { get; set; } = string.Empty;

        public double Thickness { get; set; } = 110;

        public string Justification { get; set; } = WallJustification.Left;

        /// <summary>Lệch tim (mm, dương = sang trái) — nút Lệch trái / Tim / Lệch phải ở nhóm "Sửa tường".</summary>
        public double AxisOffset { get; set; }

        public bool Hatch { get; set; } = true;

        /// <summary>"Nhập trực tiếp chiều cao tường".</summary>
        public bool ManualHeight { get; set; }

        public double ManualHeightValue { get; set; } = 3200;

        /// <summary>Mặc định giống ảnh mẫu: Trái = trát trong hết; Phải = trát ngoài cao 2700; Trên / Dưới không trát.</summary>
        public WallFinishes Finishes { get; set; } = new WallFinishes
        {
            Left = new WallFinish(FinishType.Inner, 15, true, 0),
            Right = new WallFinish(FinishType.Outer, 15, false, 2700),
            Top = WallFinish.None(),
            Bottom = WallFinish.None(),
        };

        /// <summary>Tạo template từ cài đặt dự án: vật liệu đầu tiên, chiều cao theo cài đặt.</summary>
        public static WallTemplate FromSettings(ProjectSettings settings)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return new WallTemplate
            {
                MaterialId = settings.Materials.FirstOrDefault()?.Id ?? string.Empty,
                ManualHeightValue = SettingsRules.WallHeight(settings),
            };
        }

        /// <summary>Nạp thông số của một tường có sẵn (nút "Chọn tường Sửa").</summary>
        public static WallTemplate FromWall(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            return new WallTemplate
            {
                Name = wall.Name,
                TypeId = wall.TypeId,
                MaterialId = wall.MaterialId,
                Thickness = wall.Thickness,
                Justification = wall.Justification,
                AxisOffset = wall.AxisOffset,
                Hatch = wall.Hatch,
                ManualHeight = wall.IsManualHeight,
                ManualHeightValue = wall.Height,
                Finishes = CloneFinishes(wall.Finishes),
            };
        }

        /// <summary>
        /// Sửa NHIỀU tường cùng lúc: chỉ những thông số người dùng đã đổi (khác <paramref name="loaded"/>) mới áp vào
        /// <paramref name="wall"/>; thông số không đổi giữ nguyên giá trị riêng của từng tường (vd. tên T1, T2 không bị gộp).
        /// </summary>
        public static WallTemplate MergeChanges(WallTemplate loaded, WallTemplate edited, Wall wall)
        {
            if (loaded is null)
            {
                throw new ArgumentNullException(nameof(loaded));
            }

            if (edited is null)
            {
                throw new ArgumentNullException(nameof(edited));
            }

            WallTemplate result = FromWall(wall);
            if (!string.Equals(loaded.Name, edited.Name, StringComparison.Ordinal))
            {
                result.Name = edited.Name;
            }

            if (!string.Equals(loaded.TypeId, edited.TypeId, StringComparison.Ordinal))
            {
                result.TypeId = edited.TypeId;
            }

            if (!string.Equals(loaded.MaterialId, edited.MaterialId, StringComparison.Ordinal))
            {
                result.MaterialId = edited.MaterialId;
            }

            bool placementChanged = !string.Equals(loaded.Justification, edited.Justification, StringComparison.Ordinal)
                || Math.Abs(loaded.AxisOffset - edited.AxisOffset) > Tolerance.Length;
            if (placementChanged)
            {
                // Người dùng chọn lại "Vẽ từ" / lệch tim → đặt thân tường theo đường vẽ (tim trục) như trên tab.
                result.Justification = edited.Justification;
                result.AxisOffset = edited.AxisOffset;
            }

            if (!loaded.Thickness.Equals(edited.Thickness))
            {
                if (!placementChanged)
                {
                    // Chỉ đổi bề dày → GIỮ NGUYÊN TIM thân tường, dày ra đều hai bên (spec wall-edit.md, chốt 19/10).
                    result.Justification = WallJustification.Center;
                    result.AxisOffset = wall.CenterOffset;
                }

                result.Thickness = edited.Thickness;
            }

            if (loaded.Hatch != edited.Hatch)
            {
                result.Hatch = edited.Hatch;
            }

            if (loaded.ManualHeight != edited.ManualHeight || !loaded.ManualHeightValue.Equals(edited.ManualHeightValue))
            {
                result.ManualHeight = edited.ManualHeight;
                result.ManualHeightValue = edited.ManualHeightValue;
            }

            result.Finishes.Left = PickFinish(loaded.Finishes.Left, edited.Finishes.Left, result.Finishes.Left);
            result.Finishes.Right = PickFinish(loaded.Finishes.Right, edited.Finishes.Right, result.Finishes.Right);
            result.Finishes.Top = PickFinish(loaded.Finishes.Top, edited.Finishes.Top, result.Finishes.Top);
            result.Finishes.Bottom = PickFinish(loaded.Finishes.Bottom, edited.Finishes.Bottom, result.Finishes.Bottom);
            return result;
        }

        public WallTemplate Clone()
        {
            WallTemplate copy = (WallTemplate)MemberwiseClone();
            copy.Finishes = CloneFinishes(Finishes);
            return copy;
        }

        /// <summary>Tạo tường mới theo đường vẽ. Ném <see cref="ArgumentException"/> nếu dữ liệu không hợp lệ.</summary>
        public Wall CreateWall(IEnumerable<Vector2> points, bool closed, ProjectSettings settings)
        {
            if (points is null)
            {
                throw new ArgumentNullException(nameof(points));
            }

            Wall wall = Wall.CreateNew();
            wall.Closed = closed;
            wall.Path = Polyline2.RemoveDuplicates(points, closed).Select(p => new WallVertex(p.X, p.Y)).ToList();
            ApplyParameters(wall, settings);
            wall.NameLocked = false;
            ThrowIfInvalid(wall);
            return wall;
        }

        /// <summary>Tạo tường có đoạn cung (G5): đỉnh kèm bulge của đoạn tới đỉnh sau. Ném <see cref="ArgumentException"/> nếu không hợp lệ.</summary>
        public Wall CreateWall(IEnumerable<WallVertex> vertices, bool closed, ProjectSettings settings)
        {
            if (vertices is null)
            {
                throw new ArgumentNullException(nameof(vertices));
            }

            Wall wall = Wall.CreateNew();
            wall.Closed = closed;
            wall.Path = WallPath.Clean(vertices, closed);
            ApplyParameters(wall, settings);
            wall.NameLocked = false;
            ThrowIfInvalid(wall);
            return wall;
        }

        /// <summary>
        /// Áp thông số template vào tường có sẵn (giữ id, đường vẽ). Đổi tên → khóa tên (đánh số tự động không đè).
        /// </summary>
        public void ApplyTo(Wall wall, ProjectSettings settings)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            string oldName = wall.Name;
            ApplyParameters(wall, settings);
            if (!string.Equals(oldName, wall.Name, StringComparison.Ordinal))
            {
                wall.NameLocked = true;
            }

            ThrowIfInvalid(wall);
        }

        /// <summary>
        /// "Áp dụng lại" cài đặt cho tường đã vẽ (spec settings-apply): tường chiều cao tự động tính lại theo cài đặt.
        /// Trả về true nếu dữ liệu tường thay đổi.
        /// </summary>
        public static bool RefreshFromSettings(Wall wall, ProjectSettings settings)
        {
            if (wall is null || settings is null || wall.IsManualHeight)
            {
                return false;
            }

            double height = SettingsRules.WallHeight(settings);
            double baseElevation = settings.Levels.WallBaseElevation;
            string levelId = settings.Levels.LevelId ?? string.Empty;
            bool changed = Math.Abs(wall.Height - height) > Tolerance.Length || Math.Abs(wall.BaseElevation - baseElevation) > Tolerance.Length
                || !string.Equals(wall.LevelId, levelId, StringComparison.Ordinal);
            wall.Height = height;
            wall.BaseElevation = baseElevation;
            wall.LevelId = levelId;
            return changed;
        }

        private void ApplyParameters(Wall wall, ProjectSettings settings)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            wall.Name = string.IsNullOrWhiteSpace(Name) ? "T" : Name.Trim();
            wall.TypeId = TypeId ?? string.Empty;
            wall.MaterialId = MaterialId ?? string.Empty;
            wall.Hatch = Hatch;
            wall.Thickness = Thickness;
            wall.Justification = Justification;
            wall.AxisOffset = AxisOffset;
            wall.HeightMode = ManualHeight ? WallHeightMode.Manual : WallHeightMode.Auto;
            wall.Height = ManualHeight ? ManualHeightValue : SettingsRules.WallHeight(settings);
            wall.BaseElevation = settings.Levels.WallBaseElevation;
            wall.LevelId = settings.Levels.LevelId ?? string.Empty;
            wall.Finishes = CloneFinishes(Finishes);
        }

        private static void ThrowIfInvalid(Wall wall)
        {
            IReadOnlyList<string> errors = WallValidator.Validate(wall);
            if (errors.Count > 0)
            {
                throw new ArgumentException(string.Join(" ", errors));
            }
        }

        private static WallFinish PickFinish(WallFinish loaded, WallFinish edited, WallFinish own)
        {
            bool changed = !string.Equals(JsonCodec.Serialize(loaded), JsonCodec.Serialize(edited), StringComparison.Ordinal);
            return changed ? JsonCodec.Deserialize<WallFinish>(JsonCodec.Serialize(edited)) : own;
        }

        private static WallFinishes CloneFinishes(WallFinishes finishes) =>
            JsonCodec.Deserialize<WallFinishes>(JsonCodec.Serialize(finishes));
    }
}
