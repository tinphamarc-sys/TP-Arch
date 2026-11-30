using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Tham số của BLOCK ĐỘNG trên block reference (ADR-0011 I8): đọc danh sách (tên, loại, giá trị) và đặt giá trị. Block động chỉ vẽ được bằng
    /// Block Editor — .NET chỉ đọc / đặt giá trị trên block có sẵn (docs/api-cheatsheet/pitfalls.md). Gọi khi reference đã nằm trong bản vẽ.
    /// </summary>
    public static class DynamicBlocks
    {
        /// <summary>Tham số động của <paramref name="reference"/> (bỏ "Origin"); block thường → rỗng.</summary>
        public static List<DynamicParameterInfo> Parameters(BlockReference reference)
        {
            var result = new List<DynamicParameterInfo>();
            if (reference is null || !reference.IsDynamicBlock)
            {
                return result;
            }

            foreach (DynamicBlockReferenceProperty property in reference.DynamicBlockReferencePropertyCollection)
            {
                if (string.Equals(property.PropertyName, "Origin", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                result.Add(new DynamicParameterInfo(property.PropertyName, KindOf(property), Number(property.Value)));
            }

            return result;
        }

        /// <summary>
        /// Đặt giá trị theo tên (không phân biệt hoa thường / khoảng trắng / "_", <see cref="DynamicDoors.Is"/>). Tham số chỉ đọc / không có /
        /// giá trị không nhận → ghi vào <paramref name="warnings"/>, không ném lỗi. Trả số tham số đã đặt.
        /// </summary>
        /// <param name="mapHint">Chỗ sửa bảng ánh xạ để ghi trong cảnh báo (mặc định: thư viện cửa).</param>
        public static int Set(BlockReference reference, IReadOnlyDictionary<string, double> values, ICollection<string> warnings,
            string mapHint = "model (Thư viện cửa › Gắn block động)")
        {
            if (reference is null || values is null || values.Count == 0)
            {
                return 0;
            }

            if (!reference.IsDynamicBlock)
            {
                warnings?.Add($"Block {reference.Name} không còn là block động — không đặt được {string.Join(", ", values.Keys)}.");
                return 0;
            }

            int count = 0;
            var missing = new HashSet<string>(values.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (DynamicBlockReferenceProperty property in reference.DynamicBlockReferencePropertyCollection)
            {
                string? key = values.Keys.FirstOrDefault(k => DynamicDoors.Is(property.PropertyName, k));
                if (key is null)
                {
                    continue;
                }

                missing.Remove(key);
                if (property.ReadOnly)
                {
                    warnings?.Add($"Tham số {property.PropertyName} chỉ đọc — bỏ qua.");
                    continue;
                }

                try
                {
                    object? converted = Convert(property.Value, values[key]);
                    if (converted != null && !Equals(property.Value, converted))
                    {
                        property.Value = converted;
                    }

                    count++;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    warnings?.Add($"Tham số {property.PropertyName} không nhận giá trị {values[key]:0.###}: {ex.Message}");
                }
            }

            foreach (string name in missing)
            {
                warnings?.Add($"Block {reference.Name} không có tham số động \"{name}\" — sửa bảng ánh xạ ở {mapHint}.");
            }

            return count;
        }

        /// <summary>
        /// Áp các trường "Tham số …" (<see cref="TPArch.Core.Interop.ChangeFields.DynamicPrefix"/>, giá trị sau = <c>After</c>) của đối tác lên
        /// <paramref name="reference"/> (ADR-0011 I8c — đồ / ký hiệu block động): số → số, chữ (Visibility / Lookup) → chữ nếu là giá trị cho phép.
        /// Tham số không có / chỉ đọc / giá trị sai → <paramref name="warnings"/>. Trả số tham số đã đặt.
        /// </summary>
        public static int ApplyChanges(BlockReference reference, IEnumerable<TPArch.Core.Interop.FieldChange> fields, ICollection<string> warnings)
        {
            if (reference is null || !reference.IsDynamicBlock)
            {
                return 0;
            }

            int count = 0;
            foreach (TPArch.Core.Interop.FieldChange field in fields ?? Enumerable.Empty<TPArch.Core.Interop.FieldChange>())
            {
                if (!field.Field.StartsWith(TPArch.Core.Interop.ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string name = field.Field.Substring(TPArch.Core.Interop.ChangeFields.DynamicPrefix.Length);
                DynamicBlockReferenceProperty? property = reference.DynamicBlockReferencePropertyCollection.Cast<DynamicBlockReferenceProperty>()
                    .FirstOrDefault(p => DynamicDoors.Is(p.PropertyName, name));
                if (property is null || property.ReadOnly)
                {
                    warnings?.Add($"Bỏ qua tham số động {name} (block của bạn không có / chỉ đọc).");
                    continue;
                }

                try
                {
                    object? value = property.Value is string
                        ? Allowed(property, field.After)
                        : TPArch.Core.Interop.AttributeValues.TryParseNumber(field.After, out double number) ? Convert(property.Value, number) : null;
                    if (value is null)
                    {
                        warnings?.Add($"Bỏ qua tham số động {name} = \"{field.After}\" (giá trị không hợp lệ).");
                        continue;
                    }

                    property.Value = value;
                    count++;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    warnings?.Add($"Tham số {name} không nhận giá trị \"{field.After}\": {ex.Message}");
                }
            }

            return count;
        }

        private static string? Allowed(DynamicBlockReferenceProperty property, string? text)
        {
            object[] allowed = property.GetAllowedValues() ?? Array.Empty<object>();
            if (allowed.Length == 0)
            {
                return text ?? string.Empty;
            }

            return allowed.Select(a => a?.ToString()).FirstOrDefault(a => string.Equals(a, text, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Loại tham số: khoảng cách / góc theo đơn vị; số nguyên hai trạng thái = lật (Flip).</summary>
        internal static DynamicParameterKind KindOf(DynamicBlockReferenceProperty property)
        {
            switch (property.UnitsType)
            {
                case DynamicBlockReferencePropertyUnitsType.Distance:
                    return DynamicParameterKind.Distance;
                case DynamicBlockReferencePropertyUnitsType.Angular:
                    return DynamicParameterKind.Angle;
            }

            object? value = property.Value;
            if (value is short || value is int)
            {
                object[] allowed = property.GetAllowedValues() ?? Array.Empty<object>();
                if (allowed.Length == 2)
                {
                    return DynamicParameterKind.Flip;
                }
            }

            return DynamicParameterKind.Other;
        }

        internal static object? Convert(object? current, double value)
        {
            switch (current)
            {
                case double _:
                    return value;
                case float _:
                    return (float)value;
                case short _:
                    return (short)Math.Round(value);
                case int _:
                    return (int)Math.Round(value);
                case long _:
                    return (long)Math.Round(value);
                default:
                    return null; // chuỗi (Visibility…) — không đặt bằng số
            }
        }

        internal static double Number(object? value)
        {
            switch (value)
            {
                case double d:
                    return d;
                case float f:
                    return f;
                case short s:
                    return s;
                case int i:
                    return i;
                case long l:
                    return l;
                default:
                    return 0;
            }
        }
    }
}
