using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>Mặt cắt phòng bị sửa tay lệch mô hình (B5) — báo "không khớp" + lệnh Cho khớp.</summary>
    internal sealed class SectionMismatch
    {
        public string DeployId { get; set; } = string.Empty;

        public string ViewKey { get; set; } = string.Empty;

        /// <summary>"Mặt cắt A – P1".</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>Thông số đọc ngược được (rỗng = chỉ có nét vẽ thêm, mô hình đã đổi).</summary>
        public SectionEdits Edits { get; set; } = new SectionEdits();

        /// <summary>Mô hình đã đổi so với lúc vẽ block.</summary>
        public bool ModelChanged { get; set; }

        /// <summary>Phòng của bộ (mã) — ghi cao trần / lớp khi cho khớp theo mặt cắt.</summary>
        public string RoomId { get; set; } = string.Empty;
    }

    /// <summary>
    /// Mặt cắt phòng thành block nhóm (B5, ADR-0022, spec room-deploy "B5"): nét cắt / nhìn + hatch vào block <c>{DA}-MC&lt;hướng&gt;-&lt;phòng&gt;-TUONG</c> (gốc = trục đầu × cos sàn),
    /// chú thích ở ngoài. Block chưa sửa tay → mô hình đổi thì dựng lại nội dung; đã sửa tay → giữ + báo lệch (đọc ngược cao trần / lớp / cửa).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Mặt cắt sửa tay lệch mô hình gặp trong lần vẽ này.</summary>
        internal List<SectionMismatch> SectionMismatches { get; } = new List<SectionMismatch>();

        /// <summary>Mặt cắt ("mã bộ/hình") dựng lại theo mô hình dù đã sửa tay (lệnh Cho khớp → B).</summary>
        internal HashSet<string> RebuildSections { get; } = new HashSet<string>(StringComparer.Ordinal);

        internal static string SectionKey(string deployId, string viewKey) => (deployId ?? string.Empty) + "/" + (viewKey ?? string.Empty);

        /// <summary>Hình là mặt cắt phòng vẽ theo block nhóm: tầng của phòng đã đóng block (như mặt bằng B4).</summary>
        private static bool UsesSectionBlock(RoomViewDrawing view, RoomDeploySource source) =>
            view.Kind == RoomViewDrawing.ElevationKind && view.Mapping != null && source.GroupBlocks.Count > 0;

        /// <summary>Mặt cắt ("mã bộ/hình") đã xét trong lần vẽ này — mặt cắt còn lại của bộ (tắt / không còn vẽ theo block) chỉ đánh dấu đã xem.</summary>
        private readonly HashSet<string> _handledSections = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Block mặt cắt của hình — gọi MỖI lần vẽ bộ, kể cả khi bản chèn đã bị dời tay (giữ): định nghĩa vẫn cập nhật theo mô hình / ghi đã xem. Trả id + gốc block (toạ
        /// độ hình) để chèn; lỗi → Null + cảnh báo (không nuốt im lặng: mặt cắt mất hết nét).
        /// </summary>
        private (ObjectId Id, Vector2 Origin) PrepareSectionBlock(RoomViewDrawing view, RoomDeploy deploy, RoomDeploySource source, double scale)
        {
            _handledSections.Add(SectionKey(deploy.Id, view.Key));
            List<Entity>? capture = _capture;
            _capture = null; // nét trong block không phải nét rời của bộ
            try
            {
                return EnsureSectionBlock(view, deploy, source, scale);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Block mặt cắt phòng " + view.Key, ex);
                Warnings.Add($"Mặt cắt {view.Key}: chưa tạo được block mặt cắt ({ex.ErrorStatus}: {ex.Message}).");
                return (ObjectId.Null, view.BlockOrigin);
            }
            finally
            {
                _capture = capture;
            }
        }

        /// <summary>Bản chèn block mặt cắt tại gốc block (chỗ đặt <paramref name="o"/>).</summary>
        private Entity? SectionInsert(BlockTableRecord space, ObjectId blockId, Vector2 origin, Vector2 o)
        {
            if (blockId.IsNull || blockId.IsErased)
            {
                return null;
            }

            var reference = new BlockReference((o + origin).ToPoint3d(), blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = _db.LayerZero;
            _tr.AppendTo(space, reference);
            reference.SetByLayer();
            return reference;
        }

        /// <summary>Mặt cắt của bộ không vẽ trong lần này (đã tắt, tầng đã trả block…) mà có sửa tay chưa xem → ghi đã xem (bộ theo dõi không gửi đồng bộ lặp).</summary>
        private void MarkUnhandledSections(RoomDeploy deploy)
        {
            foreach ((ObjectId id, GroupBlockData data) in GroupBlockSpaces.SectionDefinitions(_tr, _db).Where(d => d.Data.DeployId == deploy.Id))
            {
                if (_handledSections.Contains(SectionKey(deploy.Id, data.ViewKey)))
                {
                    continue;
                }

                string actual = SectionContentHash(id);
                if (!string.Equals(actual, data.ContentHash, StringComparison.Ordinal) && !string.Equals(actual, data.SeenHash, StringComparison.Ordinal))
                {
                    data.SeenHash = actual;
                    GroupBlockSpaces.Write(_tr, id, data);
                }
            }
        }

        /// <summary>Block mặt cắt của hình: chưa có → tạo; chưa sửa tay + mô hình đổi → dựng lại; đã sửa tay → giữ (chèn theo gốc cũ), ghi lệch.</summary>
        private (ObjectId Id, Vector2 Origin) EnsureSectionBlock(RoomViewDrawing view, RoomDeploy deploy, RoomDeploySource source, double scale)
        {
            string generated = SectionBlockRules.GeneratedHash(view);
            (ObjectId Id, GroupBlockData Data) found = GroupBlockSpaces.SectionDefinitions(_tr, _db)
                .FirstOrDefault(d => d.Data.DeployId == deploy.Id && d.Data.ViewKey == view.Key);
            if (!found.Id.IsNull)
            {
                GroupBlockData data = found.Data;
                string actual = SectionContentHash(found.Id);
                bool edited = !string.Equals(actual, data.ContentHash, StringComparison.Ordinal);
                if (!edited && string.Equals(data.ModelHash, generated, StringComparison.Ordinal))
                {
                    return (found.Id, data.Origin);
                }

                if (edited && !RebuildSections.Contains(SectionKey(deploy.Id, view.Key)))
                {
                    SectionEdits edits = SafeReadBack(found.Id, data, source);
                    bool modelChanged = !string.Equals(data.ModelHash, generated, StringComparison.Ordinal);
                    if (modelChanged || !edits.IsEmpty)
                    {
                        SectionMismatches.Add(new SectionMismatch
                        {
                            DeployId = deploy.Id,
                            ViewKey = view.Key,
                            Title = SectionTitle(view, source),
                            Edits = edits,
                            ModelChanged = modelChanged,
                            RoomId = source.Room.Id,
                        });
                    }

                    if (!string.Equals(data.SeenHash, actual, StringComparison.Ordinal))
                    {
                        data.SeenHash = actual; // đã xét bản sửa này — không gửi đồng bộ lặp sau mỗi lệnh
                        GroupBlockSpaces.Write(_tr, found.Id, data);
                    }

                    return (found.Id, data.Origin); // nội dung theo gốc lúc vẽ — chèn đúng chỗ cũ trong lúc chờ Cho khớp
                }

                try
                {
                    FillSection(found.Id, view, deploy, scale);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Dựng dở: đóng dấu nội dung hiện có (không thành "sửa tay"), để băm mô hình trống → lần sau thử lại.
                    data.ContentHash = SectionContentHash(found.Id);
                    data.ModelHash = string.Empty;
                    GroupBlockSpaces.Write(_tr, found.Id, data);
                    throw;
                }

                Stamp(found.Id, data, view, generated);
                GroupBlockSpaces.RefreshReferences(_tr, found.Id);
                return (found.Id, view.BlockOrigin);
            }

            Room room = source.Room;
            ProjectInfo info = _project.Info ?? new ProjectInfo();
            string name = GroupBlockNames.Compose(_settings.Naming?.GroupBlock, GroupBlockNames.ProjectCode(info),
                GroupBlockNames.SectionLocation(view.Key, room.Number), GroupBlockGroups.Walls);
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForWrite);
            string free = name;
            for (int i = 2; table.Has(free); i++)
            {
                free = name + "-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            var record = new BlockTableRecord
            {
                Name = free,
                Units = _db.Insunits,
                Comments = "TP-Arch: mặt cắt phòng (block nhóm) — sửa bằng REFEDIT / BEDIT; tool báo khi mặt cắt khác mặt bằng.",
            };
            ObjectId id = table.Add(record);
            _tr.AddNewlyCreatedDBObject(record, true);
            try
            {
                FillSection(id, view, deploy, scale);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                record.Erase(); // không để block rỗng không dữ liệu (lần sau tên thêm "-2")
                throw;
            }

            var created = new GroupBlockData
            {
                LevelId = room.LevelId ?? string.Empty,
                Group = GroupBlockGroups.Walls,
                Location = GroupBlockNames.SectionLocation(view.Key, room.Number),
                ViewKind = SectionBlockRules.Kind,
                DeployId = deploy.Id,
                ViewKey = view.Key,
            };
            Stamp(id, created, view, generated);
            return (id, view.BlockOrigin);
        }

        /// <summary>Đọc ngược không làm hỏng lần vẽ: lỗi bất kỳ → ghi nhật ký, coi như không đọc được gì.</summary>
        private SectionEdits SafeReadBack(ObjectId blockId, GroupBlockData data, RoomDeploySource source)
        {
            try
            {
                return ReadSectionBack(blockId, data, source);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Đọc ngược mặt cắt " + data.ViewKey, ex);
                return new SectionEdits();
            }
        }

        private void Stamp(ObjectId id, GroupBlockData data, RoomViewDrawing view, string generated)
        {
            data.ContentHash = SectionContentHash(id);
            data.ModelHash = generated;
            data.SeenHash = string.Empty;
            data.Mapping = view.Mapping;
            data.OriginX = view.BlockOrigin.X; // mặt cắt: gốc block trong toạ độ của hình (không phải toạ độ thật như block mặt bằng)
            data.OriginY = view.BlockOrigin.Y;
            GroupBlockSpaces.Write(_tr, id, data);
        }

        private string SectionTitle(RoomViewDrawing view, RoomDeploySource source) =>
            ("Mặt cắt " + view.Key + " – " + (string.IsNullOrWhiteSpace(source.Room.Number) ? source.Room.Name : source.Room.Number)).Trim();

        /// <summary>Xóa nội dung cũ, vẽ phần trong block của hình (toạ độ hình − gốc), mỗi nét có thẻ TPA_REPR (nét đo được: khóa "/M/").</summary>
        private void FillSection(ObjectId blockId, RoomViewDrawing view, RoomDeploy deploy, double scale)
        {
            var record = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            foreach (ObjectId old in record)
            {
                if (!old.IsErased)
                {
                    _tr.GetObject(old, OpenMode.ForWrite, false, true).Erase();
                }
            }

            SymbolTables.EnsureRegApp(_tr, _db, DeployTag.App);
            Vector2 o = new Vector2(0, 0) - view.BlockOrigin;
            int index = 0;
            void Tag(Entity? entity, string role, DeploySource src, string measure)
            {
                if (entity is null)
                {
                    return;
                }

                var tag = new DeployTag
                {
                    DeployId = deploy.Id,
                    View = view.Key,
                    Role = role,
                    SourceKind = src.Kind,
                    SourceId = src.Id,
                    Key = measure.Length > 0 ? view.Key + "/M/" + measure : view.Key + "/B/" + (index++).ToString(System.Globalization.CultureInfo.InvariantCulture),
                };
                DeployRepresentation.Write(entity, tag.WithFingerprint(DeployRepresentation.Fingerprint(entity)));
            }

            double? saved = _textHeightOverride;
            _textHeightOverride = _settings.PaperTextHeightMm * scale;
            try
            {
                foreach (DeployHatch hatch in view.Hatches.Where(SectionBlockRules.InBlock))
                {
                    Tag(Fill(record, hatch, o, scale), DeployLayers.Hatch, hatch.Source, string.Empty); // hatch trước → nằm dưới nét
                }

                foreach (DeployLine line in view.Lines.Where(SectionBlockRules.InBlock))
                {
                    Tag(Stroke(record, EntityFactory.CreateLine(Shift(line.Line, o)), line.Kind, scale, line.LayerRole), line.Kind.ToString(), line.Source, line.Measure);
                }

                foreach (DeployPolyline polyline in view.Polylines.Where(SectionBlockRules.InBlock))
                {
                    Tag(Styled(Stroke(record, Poly(polyline, o), polyline.Kind, scale, polyline.LayerRole), polyline), polyline.Kind.ToString(), polyline.Source, polyline.MeasureKey); // nét cửa = polyline đo được (28/11)
                }

                foreach (DeployDoorBlock door in view.DoorBlocks)
                {
                    Tag(DoorInsert(record, door, o, scale), DeployLayers.Door, door.Source, string.Empty); // cửa theo mẫu (door-views.md DV2)
                }
            }
            finally
            {
                _textHeightOverride = saved;
            }
        }

        /// <summary>Băm vân tay mọi nét trong block (cả nét đối tác vẽ thêm, không thẻ) — khác lúc tool vẽ = đã sửa tay.</summary>
        private string SectionContentHash(ObjectId blockId)
        {
            var fingerprints = new List<string>();
            foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead))
            {
                if (!id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                {
                    fingerprints.Add(DeployRepresentation.Fingerprint(entity));
                }
            }

            return SectionBlockRules.ContentHash(fingerprints);
        }

        /// <summary>Đọc ngược nét đo được trong block (toạ độ block + gốc = toạ độ hình) → thông số mô hình theo mặt cắt.</summary>
        internal SectionEdits ReadSectionBack(ObjectId blockId, GroupBlockData data, RoomDeploySource source)
        {
            var readings = new List<SectionReading>();
            Vector2 origin = data.Origin;
            foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead))
            {
                if (!id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is Polyline shape && DeployRepresentation.Read(shape) is DeployTag shapeTag)
                {
                    // Ô cửa = polyline kín đo được từng cạnh (28/11): đỉnh (toạ độ block + gốc = toạ độ hình) → đọc theo cạnh.
                    int m = shapeTag.Key.IndexOf("/M/", StringComparison.Ordinal);
                    if (m >= 0)
                    {
                        var points = new List<Vector2>();
                        for (int i = 0; i < shape.NumberOfVertices; i++)
                        {
                            Autodesk.AutoCAD.Geometry.Point2d p = shape.GetPoint2dAt(i);
                            points.Add(new Vector2(p.X + origin.X, p.Y + origin.Y));
                        }

                        readings.AddRange(SectionMeasures.PolylineReadings(shapeTag.Key.Substring(m + 3), points, shape.Closed));
                    }

                    continue;
                }

                if (id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead) is Line line) || !(DeployRepresentation.Read(line) is DeployTag tag))
                {
                    continue;
                }

                int at = tag.Key.IndexOf("/M/", StringComparison.Ordinal);
                if (at < 0 || !SectionMeasures.TryParse(tag.Key.Substring(at + 3), out string target, out double expected))
                {
                    continue;
                }

                // Đầu nét lệch nhiều hơn (grip một đầu cũng đọc đủ, không chỉ nửa).
                bool horizontal = SectionMeasures.IsHorizontal(target);
                double a = (horizontal ? line.StartPoint.Y + origin.Y : line.StartPoint.X + origin.X);
                double b = (horizontal ? line.EndPoint.Y + origin.Y : line.EndPoint.X + origin.X);
                double actual = Math.Abs(a - expected) >= Math.Abs(b - expected) ? a : b;
                readings.Add(new SectionReading(target, expected, actual));
            }

            return data.Mapping is SectionMapping mapping
                ? SectionReadBack.Read(readings, source.Input.Room, source.Input.Openings, mapping)
                : new SectionEdits();
        }

        /// <summary>
        /// Mặt cắt sửa tay lệch mô hình của bộ (lệnh Cho khớp): cùng điều kiện báo như lúc vẽ (mô hình đổi hoặc đọc ngược được thay đổi). Cửa trong kết quả có ĐỦ rộng / cao /
        /// bậu (giá trị không đổi lấy từ mô hình) và tâm theo TOẠ ĐỘ THẬT (đã đổi từ toạ độ lưới). Chỉ đọc.
        /// </summary>
        internal List<SectionMismatch> FindSectionMismatches(RoomDeploy deploy)
        {
            var result = new List<SectionMismatch>();
            List<(ObjectId Id, GroupBlockData Data)> defs = GroupBlockSpaces.SectionDefinitions(_tr, _db).Where(d => d.Data.DeployId == deploy.Id).ToList();
            if (defs.Count == 0)
            {
                return result;
            }

            int warnings = Warnings.Count;
            RoomDeploySource? source = ReadDeploySource(deploy);
            if (source is null)
            {
                Warnings.RemoveRange(warnings, Warnings.Count - warnings);
                return result;
            }

            RoomDeployDrawing drawing = BuildDeploy(source, deploy.Clone());
            foreach ((ObjectId id, GroupBlockData data) in defs)
            {
                RoomViewDrawing? view = drawing.Views.FirstOrDefault(v => v.Kind == RoomViewDrawing.ElevationKind && v.Key == data.ViewKey);
                if (view is null || !UsesSectionBlock(view, source) || string.Equals(SectionContentHash(id), data.ContentHash, StringComparison.Ordinal))
                {
                    continue; // mặt cắt đã tắt / không còn vẽ theo block / chưa sửa tay
                }

                SectionEdits edits = SafeReadBack(id, data, source);
                bool modelChanged = !string.Equals(data.ModelHash, SectionBlockRules.GeneratedHash(view), StringComparison.Ordinal);
                if (!modelChanged && edits.IsEmpty)
                {
                    continue;
                }

                foreach (SectionOpeningEdit edit in edits.Openings)
                {
                    RoomOpening? current = source.Input.Openings.FirstOrDefault(o => o.OpeningId == edit.OpeningId);
                    edit.Center = source.ToWorld(edit.Center ?? current?.Center ?? Vector2.Zero);
                    edit.Width ??= current?.Width;
                    edit.Height ??= current?.Height;
                    edit.Sill ??= current?.Sill;
                }

                result.Add(new SectionMismatch
                {
                    DeployId = deploy.Id,
                    ViewKey = data.ViewKey,
                    Title = SectionTitle(view, source),
                    Edits = edits,
                    ModelChanged = modelChanged,
                    RoomId = source.Room.Id,
                });
            }

            return result;
        }

        /// <summary>Bộ có mặt cắt bị sửa tay CHƯA xét (băm nội dung khác cả lúc vẽ lẫn lần báo trước) — bộ theo dõi gửi đồng bộ để báo lệch.</summary>
        internal bool HasUnseenSectionEdits(RoomDeploy deploy)
        {
            foreach ((ObjectId id, GroupBlockData data) in GroupBlockSpaces.SectionDefinitions(_tr, _db).Where(d => d.Data.DeployId == deploy.Id))
            {
                string actual = SectionContentHash(id);
                if (!string.Equals(actual, data.ContentHash, StringComparison.Ordinal) && !string.Equals(actual, data.SeenHash, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Block mặt cắt không còn bản chèn nào (bộ đã xóa, mặt cắt tắt) → xóa định nghĩa. Gọi cuối ⟳.</summary>
        internal static void PurgeUnusedSections(Transaction tr, Database db)
        {
            List<(ObjectId Id, GroupBlockData Data)> sections = GroupBlockSpaces.SectionDefinitions(tr, db);
            if (sections.Count == 0)
            {
                return;
            }

            // Quét bản chèn thật ở MỌI không gian + định nghĩa block (cả bản chèn lồng trong block khác) — GetBlockReferenceIds bỏ sót bản chèn tạo trong cùng giao dịch
            // (đã thử 16/11: block vừa tạo bị xóa nhầm).
            var used = new HashSet<ObjectId>();
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId recordId in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                if (recordId.IsErased || !(tr.GetObject(recordId, OpenMode.ForRead) is BlockTableRecord owner) || owner.IsFromExternalReference)
                {
                    continue;
                }

                foreach (ObjectId id in owner)
                {
                    if (!id.IsErased && id.ObjectClass.IsDerivedFrom(referenceClass) && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                        && reference.BlockTableRecord != recordId)
                    {
                        used.Add(reference.BlockTableRecord);
                    }
                }
            }

            foreach ((ObjectId id, GroupBlockData _) in sections.Where(s => !used.Contains(s.Id)))
            {
                try
                {
                    tr.GetObject(id, OpenMode.ForWrite).Erase();
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    ProjectRuntime.Logger?.Error("Xóa block mặt cắt không dùng", ex);
                }
            }
        }
    }
}
