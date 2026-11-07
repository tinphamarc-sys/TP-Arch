using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;

namespace TPArch.Core.Components
{
    /// <summary>Tên thuộc tính (ATTDEF, ẩn) trên block cột / dầm / sàn — đối tác sửa trong Properties / EATTEDIT (ADR-0011, I5).</summary>
    public static class ComponentAttributeTags
    {
        public const string TypeCode = "MA_KIEU";
        public const string Mark = "KY_HIEU";
        public const string Width = "RONG";
        public const string Depth = "SAU";
        public const string Height = "CAO";
        public const string BaseElevation = "CAO_DO_CHAN";
        public const string TopElevation = "CAO_DO_DINH";
        public const string Thickness = "DAY";

        public static readonly IReadOnlyList<(string Tag, string Prompt)> Column = new[]
        {
            (TypeCode, "Mã kiểu cột"),
            (Mark, "Ký hiệu cột"),
            (Width, "Rộng / đường kính (mm)"),
            (Depth, "Sâu (mm)"),
            (Height, "Cao (mm)"),
            (BaseElevation, "Cao độ chân cột (mm)"),
        };

        public static readonly IReadOnlyList<(string Tag, string Prompt)> Beam = new[]
        {
            (TypeCode, "Mã kiểu dầm"),
            (Mark, "Ký hiệu dầm"),
            (Width, "Rộng (mm)"),
            (Height, "Cao tiết diện (mm)"),
            (TopElevation, "Cao độ đỉnh dầm (mm)"),
        };

        public static readonly IReadOnlyList<(string Tag, string Prompt)> Slab = new[]
        {
            (TypeCode, "Mã kiểu sàn"),
            (Mark, "Ký hiệu sàn"),
            (Thickness, "Dày (mm)"),
            (TopElevation, "Cao độ mặt sàn (mm)"),
        };
    }

    /// <summary>
    /// Cột / dầm / sàn là block reference có TÊN dễ đọc + thuộc tính ẩn (ADR-0011, spec interop I5): tên block, giá trị thuộc tính, bản sao.
    /// Thuần — test <c>ComponentObjectsTests</c>. Dữ liệu (<c>tpa.column / tpa.beam / tpa.slab</c>) vẫn là nguồn chuẩn.
    /// </summary>
    public static class ComponentObjects
    {
        public const string ColumnPrefix = "TPA_COT_";
        public const string BeamPrefix = "TPA_DAM_";
        public const string SlabPrefix = "TPA_SAN_";

        /// <summary>
        /// Block cột (hình tiết diện ở toạ độ cục bộ) DÙNG CHUNG cho các cột cùng tiết diện: <see cref="ColumnPrefix"/> + mã + băm(hình, hatch,
        /// vật liệu, <paramref name="style"/> = layer / mẫu + tỉ lệ hatch đang dùng). Đối tác thấy "TPA_COT_C400_…" có N tham chiếu.
        /// </summary>
        public static string ColumnBlockName(Column column, string? typeCode, string? style)
        {
            if (column is null)
            {
                throw new ArgumentNullException(nameof(column));
            }

            string key = string.Join("|", column.Shape, Number(column.Width), Number(column.Depth), column.Hatch ? "h" : "-",
                column.MaterialId ?? string.Empty, style ?? string.Empty);
            return Name(ColumnPrefix, typeCode, "COT", key);
        }

        /// <summary>Block riêng của một dầm / sàn (nét phụ thuộc vị trí): tiền tố + mã + băm mã đối tượng.</summary>
        public static string BlockName(string prefix, string? typeCode, string id) =>
            Name(prefix, typeCode, prefix == SlabPrefix ? "SAN" : "DAM", id ?? string.Empty);

        public static Dictionary<string, string> ColumnValues(Column column, string? typeCode) =>
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [ComponentAttributeTags.TypeCode] = typeCode ?? string.Empty,
                [ComponentAttributeTags.Mark] = column?.Mark ?? string.Empty,
                [ComponentAttributeTags.Width] = Number(column?.Width ?? 0),
                [ComponentAttributeTags.Depth] = Number(column?.Depth ?? 0),
                [ComponentAttributeTags.Height] = Number(column?.Height ?? 0),
                [ComponentAttributeTags.BaseElevation] = Number(column?.BaseElevation ?? 0),
            };

        public static Dictionary<string, string> BeamValues(Beam beam, string? typeCode) =>
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [ComponentAttributeTags.TypeCode] = typeCode ?? string.Empty,
                [ComponentAttributeTags.Mark] = beam?.Mark ?? string.Empty,
                [ComponentAttributeTags.Width] = Number(beam?.Width ?? 0),
                [ComponentAttributeTags.Height] = Number(beam?.Depth ?? 0),
                [ComponentAttributeTags.TopElevation] = Number(beam?.TopElevation ?? 0),
            };

        public static Dictionary<string, string> SlabValues(Slab slab, string? typeCode) =>
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [ComponentAttributeTags.TypeCode] = typeCode ?? string.Empty,
                [ComponentAttributeTags.Mark] = slab?.Mark ?? string.Empty,
                [ComponentAttributeTags.Thickness] = Number(slab?.Thickness ?? 0),
                [ComponentAttributeTags.TopElevation] = Number(slab?.TopElevation ?? 0),
            };

        public static string NewId() => Guid.NewGuid().ToString("D");

        private static string Name(string prefix, string? typeCode, string fallback, string key)
        {
            uint hash = 2166136261; // FNV-1a 32 bit
            foreach (char c in key)
            {
                hash ^= c;
                hash *= 16777619;
            }

            string code = new string((typeCode ?? string.Empty).ToUpperInvariant().Where(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')).ToArray());
            return prefix + (code.Length > 0 ? code : fallback) + "_" + hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        internal static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary>Kết quả áp thay đổi trên block cột / dầm / sàn vào dữ liệu.</summary>
    public sealed class ComponentSyncResult
    {
        public bool Changed { get; set; }

        /// <summary>Lỗi → KHÔNG đổi gì.</summary>
        public List<string> Errors { get; } = new List<string>();

        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Errors.Count == 0;
    }

    /// <summary>
    /// Áp thay đổi trên block cột / dầm / sàn (sửa thuộc tính; dời / xoay / lật cả block) vào dữ liệu — dùng chung cho đồng bộ trong phiên và
    /// bộ áp file đối tác (ADR-0011, I5). Kiểm tra hết trước khi đổi: có lỗi thì không đổi gì. Thuần — test <c>ComponentObjectsTests</c>.
    /// </summary>
    public static class ComponentSync
    {
        public static ComponentSyncResult ApplyColumn(Column column, IReadOnlyList<FieldChange> fields, IReadOnlyList<ColumnType> types)
        {
            if (column is null)
            {
                throw new ArgumentNullException(nameof(column));
            }

            var result = new ComponentSyncResult();
            var reader = new Fields(fields, result);
            ColumnType? type = reader.Type(types, t => t.Code, "cột", "Kiểu cột");
            string? mark = reader.Text(ComponentAttributeTags.Mark);
            double? width = reader.Positive(ComponentAttributeTags.Width, "Rộng");
            double? depth = reader.Positive(ComponentAttributeTags.Depth, "Sâu");
            double? height = reader.Positive(ComponentAttributeTags.Height, "Cao");
            double? level = reader.Number(ComponentAttributeTags.BaseElevation, "Cao độ chân cột");
            if (!result.Ok)
            {
                return result;
            }

            string before = JsonCodec.Serialize(column);
            if (type != null)
            {
                ColumnRules.ApplyTo(type, column);
            }

            if (width.HasValue || depth.HasValue)
            {
                column.Width = width ?? column.Width;
                column.Depth = column.Shape == ColumnShape.Round ? column.Width : depth ?? column.Depth;
                if (column.Shape == ColumnShape.Round && depth.HasValue && !width.HasValue)
                {
                    result.Notes.Add("Cột tròn: sửa RONG (đường kính), bỏ qua SAU.");
                }

                column.TypeId = ColumnRules.Match(types ?? Array.Empty<ColumnType>(), column)?.Id ?? string.Empty;
            }

            if (mark != null)
            {
                column.Mark = mark;
            }

            if (height.HasValue)
            {
                column.HeightByLevel = false;
                column.Height = height.Value;
            }

            if (level.HasValue)
            {
                column.BaseElevation = level.Value;
            }

            result.Changed = !string.Equals(before, JsonCodec.Serialize(column), StringComparison.Ordinal);
            return result;
        }

        public static ComponentSyncResult ApplyBeam(Beam beam, IReadOnlyList<FieldChange> fields, IReadOnlyList<BeamType> types)
        {
            if (beam is null)
            {
                throw new ArgumentNullException(nameof(beam));
            }

            var result = new ComponentSyncResult();
            var reader = new Fields(fields, result);
            BeamType? type = reader.Type(types, t => t.Code, "dầm", "Kiểu dầm");
            string? mark = reader.Text(ComponentAttributeTags.Mark);
            double? width = reader.Positive(ComponentAttributeTags.Width, "Rộng");
            double? depth = reader.Positive(ComponentAttributeTags.Height, "Cao tiết diện");
            double? top = reader.Number(ComponentAttributeTags.TopElevation, "Cao độ đỉnh dầm");
            if (!result.Ok)
            {
                return result;
            }

            string before = JsonCodec.Serialize(beam);
            if (type != null)
            {
                BeamRules.ApplyTo(type, beam);
            }

            if (width.HasValue || depth.HasValue)
            {
                beam.Width = width ?? beam.Width;
                beam.Depth = depth ?? beam.Depth;
                beam.TypeId = (types ?? Array.Empty<BeamType>())
                    .FirstOrDefault(t => Math.Abs(t.Width - beam.Width) <= Tolerance.Length && Math.Abs(t.Depth - beam.Depth) <= Tolerance.Length)?.Id
                    ?? string.Empty;
            }

            if (mark != null)
            {
                beam.Mark = mark;
            }

            if (top.HasValue)
            {
                beam.TopByLevel = false;
                beam.TopElevation = top.Value;
            }

            result.Changed = !string.Equals(before, JsonCodec.Serialize(beam), StringComparison.Ordinal);
            return result;
        }

        public static ComponentSyncResult ApplySlab(Slab slab, IReadOnlyList<FieldChange> fields, IReadOnlyList<SlabType> types)
        {
            if (slab is null)
            {
                throw new ArgumentNullException(nameof(slab));
            }

            var result = new ComponentSyncResult();
            var reader = new Fields(fields, result);
            SlabType? type = reader.Type(types, t => t.Code, "sàn", "Kiểu sàn");
            string? mark = reader.Text(ComponentAttributeTags.Mark);
            double? thickness = reader.Positive(ComponentAttributeTags.Thickness, "Dày");
            double? top = reader.Number(ComponentAttributeTags.TopElevation, "Cao độ mặt sàn");
            if (!result.Ok)
            {
                return result;
            }

            string before = JsonCodec.Serialize(slab);
            if (type != null)
            {
                SlabRules.ApplyTo(type, slab);
            }

            if (thickness.HasValue)
            {
                slab.Thickness = thickness.Value;
                slab.TypeId = (types ?? Array.Empty<SlabType>())
                    .FirstOrDefault(t => Math.Abs(t.Thickness - slab.Thickness) <= Tolerance.Length)?.Id ?? string.Empty;
            }

            if (mark != null)
            {
                slab.Mark = mark;
            }

            if (top.HasValue)
            {
                slab.TopByLevel = false;
                slab.TopElevation = top.Value;
            }

            result.Changed = !string.Equals(before, JsonCodec.Serialize(slab), StringComparison.Ordinal);
            return result;
        }

        /// <summary>Dời / xoay / lật cột theo phép biến đổi tư thế <paramref name="before"/> → <paramref name="after"/> của block.</summary>
        public static ComponentSyncResult MoveColumn(Column column, BimFingerprint before, BimFingerprint after)
        {
            ComponentSyncResult result = CheckScale(before, after);
            if (!result.Ok || column is null)
            {
                return result;
            }

            Func<Vector2, Vector2> map = BimPose.Map(before, after);
            Vector2 center = column.Center;
            Vector2 axis = map(center + ColumnRules.Rotate(new Vector2(1000, 0), column.Rotation)) - map(center);
            Vector2 moved = map(center);
            double rotation = ColumnRules.NormalizeAngle(Math.Atan2(axis.Y, axis.X));
            result.Changed = moved.DistanceTo(center) > Tolerance.Length || Math.Abs(Math.Sin(rotation - column.Rotation)) > 1e-9
                || Math.Cos(rotation - column.Rotation) < 0;
            column.Center = moved;
            column.Rotation = rotation;
            return result;
        }

        /// <summary>Dời / xoay / lật dầm: điểm đầu, điểm cuối theo phép biến đổi; lật → phía lệch tim đổi bên.</summary>
        public static ComponentSyncResult MoveBeam(Beam beam, BimFingerprint before, BimFingerprint after)
        {
            ComponentSyncResult result = CheckScale(before, after);
            if (!result.Ok || beam is null)
            {
                return result;
            }

            Func<Vector2, Vector2> map = BimPose.Map(before, after);
            Vector2 start = map(beam.Start);
            Vector2 end = map(beam.End);
            bool mirrored = BimPose.MirrorChanged(before, after);
            result.Changed = start.DistanceTo(beam.Start) > Tolerance.Length || end.DistanceTo(beam.End) > Tolerance.Length || mirrored;
            Vector2 d = end - start;
            beam.Start = start;
            beam.Angle = ColumnRules.NormalizeAngle(Math.Atan2(d.Y, d.X));
            if (mirrored)
            {
                beam.Offset = -beam.Offset;
                beam.Bulge = -beam.Bulge; // dầm cong: lật đổi chiều cung (G5b)
            }

            return result;
        }

        /// <summary>Dời / xoay / lật sàn: biên + nhãn theo phép biến đổi (biên giữ chiều ngược kim đồng hồ).</summary>
        public static ComponentSyncResult MoveSlab(Slab slab, BimFingerprint before, BimFingerprint after)
        {
            ComponentSyncResult result = CheckScale(before, after);
            if (!result.Ok || slab is null)
            {
                return result;
            }

            Func<Vector2, Vector2> map = BimPose.Map(before, after);
            List<Vector2> points = slab.Points.Select(map).ToList();
            if (Polyline2.SignedArea(points) < 0)
            {
                points.Reverse();
            }

            Vector2 label = map(slab.Label);
            result.Changed = label.DistanceTo(slab.Label) > Tolerance.Length
                || points.Zip(slab.Points, (a, b) => a.DistanceTo(b)).Any(d => d > Tolerance.Length) || BimPose.MirrorChanged(before, after);
            slab.Boundary = points.Select(p => new SlabVertex(p.X, p.Y)).ToList();
            slab.Label = label;
            return result;
        }

        private static ComponentSyncResult CheckScale(BimFingerprint before, BimFingerprint after)
        {
            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            var result = new ComponentSyncResult();
            if (!Unit(before.ScaleX) || !Unit(before.ScaleY) || !Unit(after.ScaleX) || !Unit(after.ScaleY))
            {
                result.Errors.Add("Cấu kiện không co giãn được (SCALE) — chỉ dời / xoay / lật; muốn đổi kích thước thì sửa thuộc tính.");
            }

            return result;
        }

        private static bool Unit(double scale) => Math.Abs(Math.Abs(scale) - 1) <= 1e-6;

        /// <summary>Đọc các trường thuộc tính, gom lỗi vào kết quả.</summary>
        private sealed class Fields
        {
            private readonly List<FieldChange> _fields;
            private readonly ComponentSyncResult _result;

            public Fields(IReadOnlyList<FieldChange> fields, ComponentSyncResult result)
            {
                _fields = (fields ?? Array.Empty<FieldChange>()).ToList();
                _result = result;
            }

            public T? Type<T>(IReadOnlyList<T> types, Func<T, string> code, string noun, string table)
                where T : class
            {
                if (!(Find(ComponentAttributeTags.TypeCode) is FieldChange field))
                {
                    return null;
                }

                T? type = (types ?? Array.Empty<T>()).FirstOrDefault(t => string.Equals(code(t)?.Trim(), field.After.Trim(), StringComparison.OrdinalIgnoreCase));
                if (type is null)
                {
                    _result.Errors.Add($"Không có kiểu {noun} \"{field.After}\" trong bản vẽ — tạo kiểu đó (bảng {table}) rồi áp lại.");
                }

                return type;
            }

            public string? Text(string tag) => Find(tag)?.After.Trim();

            public double? Positive(string tag, string label)
            {
                if (!(Find(tag) is FieldChange field))
                {
                    return null;
                }

                if (AttributeValues.TryParseNumber(field.After, out double value) && value > 0)
                {
                    return value;
                }

                _result.Errors.Add($"{label} \"{field.After}\" không phải số dương.");
                return null;
            }

            public double? Number(string tag, string label)
            {
                if (!(Find(tag) is FieldChange field))
                {
                    return null;
                }

                if (AttributeValues.TryParseNumber(field.After, out double value))
                {
                    return value;
                }

                _result.Errors.Add($"{label} \"{field.After}\" không phải số.");
                return null;
            }

            private FieldChange? Find(string tag) =>
                _fields.FirstOrDefault(f => string.Equals(f.Field, ChangeFields.AttributePrefix + tag, StringComparison.OrdinalIgnoreCase));
        }
    }
}
