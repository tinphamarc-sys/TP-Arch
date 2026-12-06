using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using Tolerance = TPArch.Core.Geometry.Tolerance;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Trục cos trên bản vẽ (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-4): mỗi trục = Polyline 2 đỉnh mang dữ liệu <see cref="LevelAxis"/> + ký hiệu cos (block cos của
    /// tool, <see cref="ViewRenderer.CreateMark"/>) + chữ tên. Danh sách handle trong từ điển bản vẽ <see cref="LevelAxisRules.RegistryKey"/> — đổi Bảng cao độ chỉ mở đúng các
    /// nét này (không duyệt cả Model — AGENTS mục 33). Người dùng dời / sửa tự do: tool chỉ cộng PHẦN CHÊNH cos khi tầng đổi (mục 29).
    /// </summary>
    internal static class LevelAxes
    {
        /// <summary>Vẽ một trục cos (toạ độ thật). Trả mã nét.</summary>
        public static ObjectId Create(Transaction tr, Database db, ProjectSettings settings, ViewRenderer views, LevelAxisDraft draft, double textHeight)
        {
            LevelAxis axis = draft.Axis;
            var line = new Polyline(2);
            line.AddVertexAt(0, new Point2d(draft.Line.Start.X, draft.Line.Start.Y), 0, 0, 0);
            line.AddVertexAt(1, new Point2d(draft.Line.End.X, draft.Line.End.Y), 0, 0, 0);
            line.SetDatabaseDefaults(db);
            line.LayerId = Layer(tr, db, settings, draft.IsZero ? LayerIds.Text : LayerIds.WallAxis);
            ObjectId id = tr.AppendToCurrentSpace(db, line);
            line.SetByLayer();

            ObjectId mark = views.CreateMark(MarkFor(axis), draft.MarkAt.ToPoint3d(), axis.Angle);
            axis.Mark = mark.Handle.Value;

            var text = new DBText { TextString = axis.Name, Height = textHeight, Position = draft.NameAt.ToPoint3d(), Rotation = axis.Angle };
            text.SetDatabaseDefaults(db);
            text.LayerId = Layer(tr, db, settings, LayerIds.Text);
            ObjectId name = tr.AppendToCurrentSpace(db, text);
            text.SetByLayer();
            Fingerprints.Stamp(tr, text, axis.Id + ":name", BimKinds.LevelAxis);
            axis.NameText = name.Handle.Value;

            EnvelopeStore.Write(tr, line, LevelAxisRules.Serializer.Wrap(axis));
            Fingerprints.Stamp(tr, line, axis.Id, BimKinds.LevelAxis);
            return id;
        }

        /// <summary>Ký hiệu cos của trục: Đồng bộ → gắn tầng (chữ theo cos tầng); Riêng → cos tự do (Offset = cos tuyệt đối).</summary>
        public static LevelMark MarkFor(LevelAxis axis) =>
            axis.Synced ? new LevelMark { LevelId = axis.LevelId } : new LevelMark { LevelId = string.Empty, Offset = axis.Cos };

        public static LevelAxis? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is Polyline line) || line.IsErased)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, line);
            return LevelAxisRules.IsLevelAxis(envelope) ? LevelAxisRules.Serializer.Unwrap(envelope!) : null;
        }

        public static void Write(Transaction tr, Polyline line, LevelAxis axis) => EnvelopeStore.Write(tr, line, LevelAxisRules.Serializer.Wrap(axis));

        /// <summary>Thêm nét vào danh sách của bản vẽ (bỏ handle đã xóa).</summary>
        public static void Register(Transaction tr, Database db, IEnumerable<ObjectId> ids)
        {
            List<long> handles = Handles(tr, db).Where(h => Alive(db, h)).ToList();
            handles.AddRange(ids.Select(i => i.Handle.Value).Where(h => !handles.Contains(h)));
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForWrite);
            using (var values = new ResultBuffer(handles.Select(h => new TypedValue((int)DxfCode.Text, h.ToString("X", CultureInfo.InvariantCulture))).ToArray()))
            {
                if (nod.Contains(LevelAxisRules.RegistryKey))
                {
                    var record = (Xrecord)tr.GetObject(nod.GetAt(LevelAxisRules.RegistryKey), OpenMode.ForWrite);
                    record.Data = values;
                }
                else
                {
                    var record = new Xrecord { Data = values };
                    nod.SetAt(LevelAxisRules.RegistryKey, record);
                    tr.AddNewlyCreatedDBObject(record, true);
                }
            }
        }

        /// <summary>
        /// Nét trục cos là bản COPY của người dùng (vân tay mang handle của nét gốc) → thành trục cos riêng của nó: mã mới, không giữ ký hiệu / chữ của bản gốc, vào danh sách
        /// (theo Bảng cao độ như mọi trục). Gọi trước khi sửa (lệnh sửa, ⟳). Trả true nếu vừa nhận.
        /// </summary>
        public static bool AdoptCopy(Transaction tr, Database db, ObjectId id, LevelAxis axis)
        {
            var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
            if (!(Fingerprints.Read(tr, line) is BimFingerprint stamped) || stamped.Handle == line.Handle.Value)
            {
                return false;
            }

            line.UpgradeOpen();
            axis.Id = Guid.NewGuid().ToString("D");
            axis.Mark = 0;
            axis.NameText = 0;
            Write(tr, line, axis);
            Fingerprints.Stamp(tr, line, axis.Id, BimKinds.LevelAxis);
            Register(tr, db, new[] { id });
            return true;
        }

        /// <summary>Mọi trục cos còn trên bản vẽ (theo danh sách).</summary>
        public static List<(ObjectId Id, LevelAxis Axis)> All(Transaction tr, Database db)
        {
            var result = new List<(ObjectId, LevelAxis)>();
            foreach (long handle in Handles(tr, db))
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && TryRead(tr, tr.GetObject(id, OpenMode.ForRead)) is LevelAxis axis)
                {
                    result.Add((id, axis));
                }
            }

            return result;
        }

        /// <summary>
        /// Bảng cao độ đổi → trục Đồng bộ dời đúng phần chênh cos (cả ký hiệu, chữ tên) và đổi tên chữ; trục Riêng / tầng đã xóa giữ nguyên. Trả số trục đã dời / đổi tên.
        /// </summary>
        public static int FollowAll(Transaction tr, Database db, ProjectModel project)
        {
            int changed = 0;
            foreach ((ObjectId id, LevelAxis axis) in All(tr, db))
            {
                double shift = LevelAxisRules.Follow(axis, project.Levels, out string? name);
                if (Math.Abs(shift) < Tolerance.Length && name is null)
                {
                    continue;
                }

                Shift(tr, db, id, axis, shift, name);
                changed++;
            }

            return changed;
        }

        /// <summary>Dời nét + ký hiệu + chữ tên theo hướng "lên" của trục <paramref name="shift"/> mm, đổi chữ tên (null = giữ); ghi lại dữ liệu (cos, tên).</summary>
        public static void Shift(Transaction tr, Database db, ObjectId id, LevelAxis axis, double shift, string? name)
        {
            var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true); // layer khóa vẫn dời được (⟳ không hỏng vì một layer khóa)
            Vector2 up = UpOf(line, axis) * shift;
            Matrix3d move = Matrix3d.Displacement(new Vector3d(up.X, up.Y, 0));
            if (Math.Abs(shift) >= Tolerance.Length)
            {
                line.TransformBy(move);
                if (Open(tr, db, axis.Mark) is BlockReference mark)
                {
                    mark.TransformBy(move); // block có thuộc tính: TransformBy để thuộc tính đi theo (mục 29)
                    if (ViewReader.TryReadMark(tr, mark) is LevelMark data && !string.IsNullOrEmpty(data.Id))
                    {
                        Fingerprints.Stamp(tr, mark, data.Id, BimKinds.LevelMark); // tool dời → vân tay mới (không bị coi là đối tác sửa ở lần ⟳ sau)
                    }
                }
            }

            if (Open(tr, db, axis.NameText) is DBText text)
            {
                if (Math.Abs(shift) >= Tolerance.Length)
                {
                    text.TransformBy(move);
                }

                if (name != null)
                {
                    text.TextString = name;
                }

                Fingerprints.Stamp(tr, text, axis.Id + ":name", BimKinds.LevelAxis);
            }

            axis.Cos += shift;
            if (name != null)
            {
                axis.Name = name;
            }

            Write(tr, line, axis);
            Fingerprints.Stamp(tr, line, axis.Id, BimKinds.LevelAxis);
        }

        /// <summary>
        /// Hướng "lên" theo hình nét HIỆN TẠI (người dùng xoay / lật nét bằng ROTATE / MIRROR — mục 29): vuông góc với nét, cùng phía với hướng lúc vẽ. Nét suy biến → hướng lúc vẽ.
        /// </summary>
        private static Vector2 UpOf(Polyline line, LevelAxis axis)
        {
            if (line.NumberOfVertices >= 2)
            {
                Point2d a = line.GetPoint2dAt(0);
                Point2d b = line.GetPoint2dAt(line.NumberOfVertices - 1);
                var d = new Vector2(b.X - a.X, b.Y - a.Y);
                if (d.Length > Tolerance.Length)
                {
                    Vector2 n = new Vector2(-d.Y, d.X) / d.Length;
                    return n.Dot(axis.Up) < 0 ? n * -1 : n;
                }
            }

            return axis.Up;
        }

        /// <summary>Mở đối tượng đi kèm để ghi (đã xóa / không còn → null).</summary>
        public static DBObject? Open(Transaction tr, Database db, long handle)
        {
            if (handle == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return null;
            }

            return tr.GetObject(id, OpenMode.ForWrite, false, true);
        }

        private static bool Alive(Database db, long handle) => db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased;

        private static List<long> Handles(Transaction tr, Database db)
        {
            var nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
            var result = new List<long>();
            if (!nod.Contains(LevelAxisRules.RegistryKey) || !(tr.GetObject(nod.GetAt(LevelAxisRules.RegistryKey), OpenMode.ForRead) is Xrecord record))
            {
                return result;
            }

            using (ResultBuffer? data = record.Data)
            {
                if (data is null)
                {
                    return result;
                }

                foreach (TypedValue value in data)
                {
                    if (value.Value is string text && long.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long handle))
                    {
                        result.Add(handle);
                    }
                }
            }

            return result;
        }

        private static ObjectId Layer(Transaction tr, Database db, ProjectSettings settings, string id) => SymbolTables.EnsureLayer(tr, db, settings.GetLayer(id));
    }
}
