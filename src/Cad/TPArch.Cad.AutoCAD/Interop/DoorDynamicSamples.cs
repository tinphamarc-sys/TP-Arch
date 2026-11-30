using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Mẫu cửa là BLOCK ĐỘNG (spec walls/door-views.md câu 2, DV4): lúc chọn mẫu — đo tham số nào làm khung bao rộng / cao thêm (<see cref="Measure"/>, thử rồi HỦY giao dịch, block
    /// của người dùng không đổi); lúc vẽ — chèn chính block đó vào định nghĩa block cửa của tool với tham số theo cỡ cửa (<see cref="Insert"/>).
    /// </summary>
    public static class DoorDynamicSamples
    {
        /// <summary>
        /// <paramref name="id"/> là bản chèn block động → tư thế + tham số + tham số rộng / cao đo được; không phải block động → null. Tham số chỉ đo được khi khung bao đổi rõ
        /// theo một chiều. Giao dịch riêng, luôn hủy (không sửa gì).
        /// </summary>
        public static DoorSampleDynamic? Measure(Database db, ObjectId id)
        {
            if (db is null || id.IsNull || id.IsErased)
            {
                return null;
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                try
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || !reference.IsDynamicBlock
                        || !(tr.GetObject(reference.DynamicBlockTableRecord, OpenMode.ForRead) is BlockTableRecord definition))
                    {
                        return null;
                    }

                    var result = new DoorSampleDynamic
                    {
                        Block = definition.Name,
                        Rotation = reference.Rotation,
                        ScaleX = reference.ScaleFactors.X,
                        ScaleY = reference.ScaleFactors.Y,
                    };
                    var numeric = new List<DynamicBlockReferenceProperty>();
                    foreach (DynamicBlockReferenceProperty property in reference.DynamicBlockReferencePropertyCollection)
                    {
                        if (string.Equals(property.PropertyName, "Origin", StringComparison.OrdinalIgnoreCase) || property.Value is null)
                        {
                            continue;
                        }

                        bool number = !(property.Value is string);
                        string text = number
                            ? DynamicBlocks.Number(property.Value).ToString("R", CultureInfo.InvariantCulture)
                            : Convert.ToString(property.Value, CultureInfo.InvariantCulture) ?? string.Empty;
                        result.Values.Add(new DoorDynamicValue(property.PropertyName, text, number));
                        if (number && !property.ReadOnly && DynamicBlocks.KindOf(property) == DynamicParameterKind.Distance)
                        {
                            numeric.Add(property);
                        }
                    }

                    if (numeric.Count > 0 && Box(reference) != null)
                    {
                        reference.UpgradeOpen();
                        var rates = new List<(string Name, double Dx, double Dy)>();
                        foreach (DynamicBlockReferenceProperty property in numeric)
                        {
                            double v = DynamicBlocks.Number(property.Value);
                            double step = Math.Max(20, Math.Abs(v) * 0.1);
                            if (Probe(reference, property, v, step) is (double dx, double dy))
                            {
                                rates.Add((property.PropertyName, dx, dy));
                            }
                        }

                        (string Name, double Dx, double Dy) width = rates.Where(r => Math.Abs(r.Dx) > 0.2 && Math.Abs(r.Dx) > 2 * Math.Abs(r.Dy)).OrderByDescending(r => Math.Abs(r.Dx)).FirstOrDefault();
                        (string Name, double Dx, double Dy) height = rates.Where(r => r.Name != width.Name && Math.Abs(r.Dy) > 0.2 && Math.Abs(r.Dy) > 2 * Math.Abs(r.Dx))
                            .OrderByDescending(r => Math.Abs(r.Dy)).FirstOrDefault();
                        if (width.Name != null)
                        {
                            result.WidthParam = width.Name;
                            result.WidthRate = width.Dx;
                        }

                        if (height.Name != null)
                        {
                            result.HeightParam = height.Name;
                            result.HeightRate = height.Dy;
                        }
                    }

                    return result;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    return null; // layer khóa / block lạ — dùng nét đã bung như mẫu thường
                }
                finally
                {
                    tr.Abort(); // KHÔNG giữ lần thử tham số — block của người dùng nguyên vẹn
                }
            }
        }

        /// <summary>Thử tăng (không được thì giảm) một tham số → khung bao đổi bao nhiêu mỗi đơn vị (rộng, cao); trả giá trị cũ.</summary>
        private static (double Dx, double Dy)? Probe(BlockReference reference, DynamicBlockReferenceProperty property, double value, double step)
        {
            if (!(Box(reference) is (double w0, double h0)))
            {
                return null;
            }

            foreach (double delta in new[] { step, -step })
            {
                try
                {
                    object? converted = DynamicBlocks.Convert(property.Value, value + delta);
                    if (converted is null)
                    {
                        return null;
                    }

                    property.Value = converted;
                    double applied = DynamicBlocks.Number(property.Value) - value;
                    (double w1, double h1) = Box(reference) ?? (w0, h0);
                    property.Value = DynamicBlocks.Convert(property.Value, value);
                    if (Math.Abs(applied) > 1e-6)
                    {
                        return ((w1 - w0) / applied, (h1 - h0) / applied);
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Giá trị ngoài khoảng cho phép — thử chiều kia.
                }
            }

            return null;
        }

        private static (double W, double H)? Box(Entity entity)
        {
            try
            {
                Extents3d box = entity.GeometricExtents;
                return (box.MaxPoint.X - box.MinPoint.X, box.MaxPoint.Y - box.MinPoint.Y);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Chèn block động <paramref name="dynamic"/> vào <paramref name="record"/> (định nghĩa đang mở ghi): tư thế như mẫu, tham số = giá trị đã tính theo cỡ cửa, rồi dời để
        /// góc dưới trái khung bao về gốc block (gốc mẫu). Bản vẽ không có block động đó → false (người gọi vẽ nét). Tham số không nhận giá trị → <paramref name="warnings"/>.
        /// </summary>
        public static bool Insert(Transaction tr, Database db, BlockTableRecord record, DoorSampleDynamic dynamic, ObjectId layerId, ICollection<string> warnings)
        {
            if (dynamic is null || dynamic.Block.Length == 0)
            {
                return false;
            }

            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (!table.Has(dynamic.Block) || !(tr.GetObject(table[dynamic.Block], OpenMode.ForRead) is BlockTableRecord definition) || !definition.IsDynamicBlock)
            {
                return false;
            }

            var reference = new BlockReference(Point3d.Origin, definition.ObjectId)
            {
                Rotation = dynamic.Rotation,
                ScaleFactors = new Scale3d(Clean(dynamic.ScaleX), Clean(dynamic.ScaleY), 1),
            };
            if (!layerId.IsNull)
            {
                reference.LayerId = layerId;
            }

            tr.AppendTo(record, reference);
            var values = dynamic.Values.GroupBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last(), StringComparer.OrdinalIgnoreCase);
            foreach (DynamicBlockReferenceProperty property in reference.DynamicBlockReferencePropertyCollection)
            {
                if (property.ReadOnly || !values.TryGetValue(property.PropertyName, out DoorDynamicValue? value))
                {
                    continue;
                }

                try
                {
                    if (value.Number)
                    {
                        if (double.TryParse(value.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
                            && DynamicBlocks.Convert(property.Value, number) is object converted && !Equals(property.Value, converted))
                        {
                            property.Value = converted;
                        }
                    }
                    else if (property.Value is string current && !string.Equals(current, value.Value, StringComparison.Ordinal))
                    {
                        property.Value = value.Value;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    warnings?.Add($"Block động {dynamic.Block}: tham số {property.PropertyName} không nhận {value.Value} ({ex.ErrorStatus}).");
                }
            }

            try
            {
                Extents3d box = reference.GeometricExtents;
                reference.TransformBy(Matrix3d.Displacement(Point3d.Origin - new Point3d(box.MinPoint.X, box.MinPoint.Y, 0)));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không có khung bao — để ở gốc.
            }

            return true;
        }

        private static double Clean(double scale) => Math.Abs(scale) < 1e-9 ? 1 : scale;
    }
}
