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
    /// Trục cos trên bản vẽ (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-4 + V4-4b): mỗi trục = Polyline 2 đỉnh mang dữ liệu <see cref="LevelAxis"/> (dấu XData
    /// <see cref="CarrierApp"/> để bộ đồng bộ nhận ra rẻ) + ký hiệu cos ở hai đầu — CÙNG block với ký hiệu cos triển khai (<see cref="LevelMarkTemplates"/>, thuộc tính COS + TEN, tên
    /// dưới vạch; AGENTS mục 31), bật / tắt theo phía (<see cref="LevelAxisMarks"/>). Danh sách handle trong từ điển bản vẽ <see cref="LevelAxisRules.RegistryKey"/> — đổi Bảng cao độ
    /// chỉ mở đúng các nét này (AGENTS mục 33). Người dùng dời / sửa tự do: tool chỉ cộng PHẦN CHÊNH cos khi tầng đổi, ký hiệu dời theo đầu nét (mục 29).
    /// </summary>
    internal static class LevelAxes
    {
        /// <summary>Dấu XData của nét trục cos (EditSync theo dõi grip / MOVE / STRETCH / COPY / ERASE — <see cref="EditSync.TrackCurves"/>).</summary>
        public const string CarrierApp = "TPA_TRUC_COS";

        /// <summary>Vẽ một trục cos (toạ độ thật) + ký hiệu theo phía. Trả mã nét.</summary>
        public static ObjectId Create(Transaction tr, Database db, LevelAxisContext context, LevelAxisDraft draft)
        {
            LevelAxis axis = draft.Axis;
            var line = new Polyline(2);
            line.AddVertexAt(0, new Point2d(draft.Line.Start.X, draft.Line.Start.Y), 0, 0, 0);
            line.AddVertexAt(1, new Point2d(draft.Line.End.X, draft.Line.End.Y), 0, 0, 0);
            line.SetDatabaseDefaults(db);
            line.LayerId = LineLayer(tr, db, context.Settings); // MỌI trục cos (kể cả ±0.000) một layer trục chuẩn — cùng layer trục cos mặt cắt triển khai (07/12)
            axis.LayerVersion = LevelAxisRules.LayerVersion;
            ObjectId id = tr.AppendToCurrentSpace(db, line);
            line.SetByLayer();
            ApplyLinetypeScale(tr, db, line, axis, context.Settings);
            axis.Store(draft.Line);
            RefreshMarks(tr, db, context, line, axis);
            return id;
        }

        /// <summary>
        /// Ký hiệu hai đầu theo dữ liệu: đầu bật → có ký hiệu (tạo mới tại đầu nét; đang có → <see cref="Dress"/>); đầu tắt → xóa. Ghi dữ liệu + vân tay nét. Nét phải mở ghi.
        /// <paramref name="keepUserErased"/>: ký hiệu người dùng đã tự xóa (ERASE) → đầu đó thành tắt riêng trục này (mục 29 — đồng bộ / ⟳ không vẽ lại cái người dùng xóa); false khi người dùng
        /// vừa bấm bật trên mini panel. <paramref name="exactScale"/>: người dùng vừa chọn tỷ lệ ở panel → ký hiệu đúng cỡ tỷ lệ đó, kể cả ký hiệu họ đã tự phóng / thu.
        /// </summary>
        public static void RefreshMarks(Transaction tr, Database db, LevelAxisContext context, Polyline line, LevelAxis axis, bool keepUserErased = false, bool exactScale = false)
        {
            FixLayer(tr, db, context.Settings, line, axis);
            Segment2 segment = LineOf(line);
            string cos = LevelAxisRules.CosText(axis, context.Project.Levels);
            double scale = axis.ScaleOr(context.Settings.DrawingScale); // tỷ lệ riêng của trục (ô Tỷ lệ — 13/12), không đặt = tỷ lệ bản vẽ
            double drawn = DrawnScale(tr, db, axis);
            foreach (bool end in new[] { false, true })
            {
                BlockReference? mark = Open(tr, db, axis.MarkAt(end)) as BlockReference;
                bool shows = LevelAxisMarks.Shows(axis, context.Look, segment, end);
                if (shows && mark is null && axis.MarkAt(end) != 0 && keepUserErased)
                {
                    LevelAxisMarks.SetOwn(axis, context.Look, segment, true); // người dùng xóa ký hiệu → tắt riêng đầu này
                    LevelAxisMarks.SetSide(axis, context.Look, segment, end, false);
                    shows = false;
                }

                if (!shows)
                {
                    mark?.Erase();
                    axis.SetMarkAt(end, 0);
                    continue;
                }

                Dictionary<string, string> values = LevelAxisMarks.Values(axis, cos);
                if (mark is null)
                {
                    Vector2 at = end ? segment.End : segment.Start;
                    mark = new BlockReference(new Point3d(at.X, at.Y, line.Elevation), Definition(LevelAxisMarks.Symbol(context.Look, axis, segment, end, cos, scale)))
                    {
                        ScaleFactors = new Scale3d(scale),
                        Rotation = LevelAxisMarks.Rotation(segment, axis),
                    };
                    mark.SetDatabaseDefaults(db);
                    mark.LayerId = StandardLayer(tr, db, context.Settings, DeployLayers.Symbol);
                    tr.AppendTo((BlockTableRecord)tr.GetObject(line.OwnerId, OpenMode.ForWrite), mark);
                    mark.SetByLayer();
                    ToolBlocks.SetAttributes(tr, mark, values);
                    axis.SetMarkAt(end, mark.Handle.Value);
                }
                else
                {
                    Dress(tr, mark, left => Definition(LevelAxisMarks.Symbol(context.Look, axis, left, cos, scale)), values,
                        LevelAxisMarks.Resize(Math.Abs(mark.ScaleFactors.X), drawn, scale, exactScale));
                }

                Fingerprints.Stamp(tr, mark, MarkId(axis.Id, end), BimKinds.LevelAxis);
            }

            if (IsOther(drawn, scale))
            {
                ApplyLinetypeScale(tr, db, line, axis, context.Settings); // đổi tỷ lệ → nét gạch chấm theo tỷ lệ mới (như lưới trục)
            }

            axis.MarkScale = scale;
            Write(tr, line, axis);
            Fingerprints.Stamp(tr, line, axis.Id, BimKinds.LevelAxis);

            ObjectId Definition(DeploySymbol symbol) => TPArch.Cad.AutoCAD.Interop.SymbolBlocks.Ensure(tr, db, symbol, StandardLayer(tr, db, context.Settings, DeployLayers.Text));
        }

        /// <summary>
        /// Ký hiệu đang có theo dữ liệu mới: đổi chữ, đổi cỡ (× <paramref name="factor"/>), đổi mẫu. Chỗ, góc, phía, cỡ, màu chữ người dùng đã đặt thì giữ (AGENTS mục 29, 37); block người dùng thay
        /// (block động / block công ty) thì chỉ đổi chữ + cỡ.
        /// </summary>
        /// <param name="definition">Định nghĩa của mẫu đang dùng, bản có vạch chạy sang trái / phải.</param>
        private static void Dress(Transaction tr, BlockReference mark, Func<bool, ObjectId> definition, Dictionary<string, string> values, double factor)
        {
            if (factor != 1)
            {
                mark.TransformBy(Matrix3d.Scaling(factor, mark.Position)); // thuộc tính đi theo
            }

            ObjectId current = ToolBlocks.DefinitionOf(mark);
            if (ToolBlocks.Is(((BlockTableRecord)tr.GetObject(current, OpenMode.ForRead)).Name, DeploySymbolKinds.Prefix(DeploySymbolKinds.Level)) && RunsLeft(tr, current) is bool left
                && definition(left) != current)
            {
                Dictionary<string, Vector3d> moved = ToolBlocks.MovedAttributes(tr, mark); // đọc TRƯỚC khi đổi block (mục 29)
                if (ToolBlocks.Mirrored(mark))
                {
                    // Người dùng đã MIRROR: bản lật gương của phía này = bản thường của phía kia → chữ dựng lại không bị ngược.
                    Scale3d scale = mark.ScaleFactors;
                    mark.Rotation += scale.Y < 0 ? Math.PI : 0;
                    mark.ScaleFactors = new Scale3d(Math.Abs(scale.X), Math.Abs(scale.Y), Math.Abs(scale.Z));
                    left = !left;
                }

                mark.BlockTableRecord = definition(left);
                ToolBlocks.SetAttributes(tr, mark, values, moved);
                return;
            }

            ToolBlocks.SetTexts(tr, mark, values);
        }

        /// <summary>Bản ký hiệu có vạch cos chạy sang trái: chữ cos canh phải (<see cref="LevelMarkTemplates.Build"/>); người dùng đã sửa mất chữ cos trong block → null.</summary>
        private static bool? RunsLeft(Transaction tr, ObjectId definition)
        {
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(definition, OpenMode.ForRead))
            {
                if (tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition text && string.Equals(text.Tag, LevelMarkTemplates.CosTag, StringComparison.OrdinalIgnoreCase))
                {
                    return text.HorizontalMode == TextHorizontalMode.TextRight;
                }
            }

            return null;
        }

        /// <summary>
        /// Tỷ lệ tool đã dùng cho ký hiệu của trục lần gần nhất; bản vẽ trước 25/12 chưa ghi → theo vân tay ký hiệu (hồi đó tool luôn đưa ký hiệu về đúng tỷ lệ); không có gì để biết → 0. Chỉ đọc.
        /// </summary>
        private static double DrawnScale(Transaction tr, Database db, LevelAxis axis)
        {
            if (axis.MarkScale > 0)
            {
                return axis.MarkScale;
            }

            foreach (long handle in new[] { axis.StartMark, axis.EndMark })
            {
                if (Alive(db, handle) && db.TryGetObjectId(new Handle(handle), out ObjectId id) && Fingerprints.Read(tr, tr.GetObject(id, OpenMode.ForRead)) is BimFingerprint print)
                {
                    return Math.Abs(print.ScaleX);
                }
            }

            return 0;
        }

        /// <summary>Tỷ lệ đã đổi so với lần vẽ trước (không rõ lần trước → không).</summary>
        private static bool IsOther(double drawn, double scale) => drawn > 0 && Math.Abs(drawn - scale) > 1e-9 * scale;

        /// <summary>Layer của nét trục cos: vai trò nét trục của hình triển khai (<see cref="LevelAxisRules.LineRole"/>) — bảng ⚙ Tiêu chuẩn, chưa có thì TPA_TK_TRUC như bộ triển khai.</summary>
        public static ObjectId LineLayer(Transaction tr, Database db, ProjectSettings settings) => StandardLayer(tr, db, settings, LevelAxisRules.LineRole);

        /// <summary>
        /// Trục vẽ trước 07/12: nét ±0.000 còn trên layer chữ do tool đặt → về layer trục chuẩn, MỘT lần (ghi bản luật — sau đó người dùng đổi layer nào cũng giữ, mục 29). Nét phải
        /// mở ghi; dữ liệu được ghi ở cuối <see cref="RefreshMarks"/>.
        /// </summary>
        private static void FixLayer(Transaction tr, Database db, ProjectSettings settings, Polyline line, LevelAxis axis)
        {
            if (axis.LayerVersion >= LevelAxisRules.LayerVersion)
            {
                return;
            }

            if (LevelAxisRules.NeedsLayerFix(axis, OnTextLayer(tr, settings, line)))
            {
                line.LayerId = LineLayer(tr, db, settings);
            }

            if (LevelAxisRules.NeedsLinetypeFix(axis))
            {
                ApplyLinetypeScale(tr, db, line, axis, settings); // trục trước 14/12: nét gạch chấm hiện như nét liền
            }

            axis.LayerVersion = LevelAxisRules.LayerVersion;
        }

        /// <summary>Nét đang nằm đúng layer chữ của bảng ⚙ Tiêu chuẩn (chỉ đọc — so tên, không tạo layer).</summary>
        private static bool OnTextLayer(Transaction tr, ProjectSettings settings, Entity line) =>
            string.Equals(((LayerTableRecord)tr.GetObject(line.LayerId, OpenMode.ForRead)).Name, settings.GetLayer(LayerIds.Text).Layer, StringComparison.OrdinalIgnoreCase);

        /// <summary>Trục bản cũ có nét ±0.000 còn trên layer chữ (chỉ đọc — ⟳ chỉ mở ghi trục phải đổi, AGENTS mục 33).</summary>
        private static bool WrongLayer(Transaction tr, ObjectId id, LevelAxis axis, ProjectSettings settings) =>
            LevelAxisRules.NeedsLinetypeFix(axis) || LevelAxisRules.NeedsLayerFix(axis, OnTextLayer(tr, settings, (Entity)tr.GetObject(id, OpenMode.ForRead)));

        /// <summary>
        /// Trục vẽ trước 06/12 (ký hiệu KHCOS ở đầu cuối + chữ tên rời) → ký hiệu dùng chung: thêm luật phía giữ ký hiệu ở đầu cuối (<see cref="LevelAxisMarks.AdoptLegacy"/>), xóa
        /// ký hiệu / chữ cũ, ghi hai đầu + dấu nét, vẽ ký hiệu mới. Trả true nếu đổi luật chung (bên gọi ghi <see cref="LevelAxisContext.Look"/>).
        /// </summary>
        public static bool Convert(Transaction tr, Database db, LevelAxisContext context, ObjectId id, LevelAxis axis)
        {
            if (!axis.Legacy)
            {
                return false;
            }

            var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true);
            bool lookChanged = axis.Mark != 0 && LevelAxisMarks.AdoptLegacy(axis, context.Look, LineOf(line));
            Open(tr, db, axis.Mark)?.Erase();
            Open(tr, db, axis.NameText)?.Erase();
            axis.Mark = 0;
            axis.NameText = 0;
            axis.Store(LineOf(line));
            RefreshMarks(tr, db, context, line, axis);
            context.LookChanged |= lookChanged;
            return lookChanged;
        }

        public static LevelAxis? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is Polyline line) || line.IsErased)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, line);
            return LevelAxisRules.IsLevelAxis(envelope) ? LevelAxisRules.Serializer.Unwrap(envelope!) : null;
        }

        /// <summary>Ghi dữ liệu trục + dấu XData (kèm handle ký hiệu — đọc được cả khi nét đã bị xóa, để dọn ký hiệu).</summary>
        public static void Write(Transaction tr, Polyline line, LevelAxis axis)
        {
            EnvelopeStore.Write(tr, line, LevelAxisRules.Serializer.Wrap(axis));
            MarkCarrier(tr, line, axis);
        }

        /// <summary>Hai đầu hiện tại của nét (đỉnh đầu / đỉnh cuối).</summary>
        public static Segment2 LineOf(Polyline line)
        {
            if (line.NumberOfVertices < 1)
            {
                return new Segment2(Vector2.Zero, Vector2.Zero);
            }

            Point2d a = line.GetPoint2dAt(0);
            Point2d b = line.GetPoint2dAt(line.NumberOfVertices - 1);
            return new Segment2(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y));
        }

        /// <summary>Đặt đầu <paramref name="end"/> của nét tại <paramref name="point"/> (đỉnh đầu / cuối).</summary>
        public static void SetEnd(Polyline line, bool end, Vector2 point) =>
            line.SetPointAt(end ? line.NumberOfVertices - 1 : 0, new Point2d(point.X, point.Y));

        /// <summary>
        /// Đầu <paramref name="end"/> của nét vừa dời → ký hiệu ở đầu đó đi theo, xoay theo hướng nét. Chỉ khi nó còn nằm ở chỗ đầu cũ và không phải món người dùng cũng vừa sửa
        /// (<paramref name="edited"/>): ký hiệu người dùng tự đặt ở đâu thì ở đó (mục 29, 37).
        /// </summary>
        public static void FollowEnd(Transaction tr, Database db, LevelAxis axis, bool end, Segment2 before, Segment2 now, ICollection<long>? edited = null)
        {
            long handle = axis.MarkAt(end);
            Vector2 from = end ? before.End : before.Start, to = end ? now.End : now.Start;
            if (from.DistanceTo(to) < Tolerance.Length || edited?.Contains(handle) == true || !(Open(tr, db, handle) is BlockReference mark)
                || PositionOf(mark).DistanceTo(from) >= Tolerance.Length)
            {
                return;
            }

            mark.TransformBy(Matrix3d.Displacement(new Vector3d(to.X - from.X, to.Y - from.Y, 0)) * Matrix3d.Rotation(LevelAxisMarks.Turn(before, now), Vector3d.ZAxis, mark.Position)); // thuộc tính đi theo
            Fingerprints.Stamp(tr, mark, MarkId(axis.Id, end), BimKinds.LevelAxis);
        }

        private static Vector2 PositionOf(BlockReference mark) => new Vector2(mark.Position.X, mark.Position.Y);

        /// <summary>Thiết lập chung của trục cos trong bản vẽ (chưa có → mặc định: tam giác, ký hiệu đầu trái).</summary>
        public static LevelAxisLook ReadLook(Transaction tr, Database db) =>
            EnvelopeStore.ReadNamed(tr, db, LevelAxisMarks.LookKey) is DataEnvelope envelope && envelope.Type == LevelAxisMarks.LookType
                ? LevelAxisMarks.LookSerializer.Unwrap(envelope)
                : new LevelAxisLook();

        public static void WriteLook(Transaction tr, Database db, LevelAxisLook look) =>
            EnvelopeStore.WriteNamed(tr, db, LevelAxisMarks.LookKey, LevelAxisMarks.LookSerializer.Wrap(look));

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
        /// Nét trục cos là bản COPY / MIRROR / dán của người dùng (vân tay mang handle của nét gốc) → thành trục cos riêng của nó: mã mới, vào danh sách. Ký hiệu chép cùng (trong
        /// <paramref name="copied"/>) là ký hiệu của bản chép, ở nguyên đầu đó; nét gốc đã mất (MIRROR bỏ gốc, cắt rồi dán) → ký hiệu còn lại của nó đi theo nét này; còn thiếu thì vẽ mới theo luật
        /// phía. Gọi trước khi sửa (lệnh sửa, đồng bộ). Trả true nếu vừa nhận.
        /// </summary>
        public static bool AdoptCopy(Transaction tr, Database db, LevelAxisContext context, ObjectId id, LevelAxis axis, ICollection<ObjectId>? copied = null)
        {
            var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
            if (!(Fingerprints.Read(tr, line) is BimFingerprint stamped) || stamped.Handle == line.Handle.Value)
            {
                return false;
            }

            line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true); // layer khóa vẫn nhận được (UpgradeOpen ném eOnLockedLayer)
            Segment2 now = LineOf(line), before = axis.StoredLine ?? now;
            BlockReference? start = CopiedMark(tr, db, axis.Id, false, before, now, copied), finish = CopiedMark(tr, db, axis.Id, true, before, now, copied);
            if (start is null && finish is null && LevelAxisMarks.Reversed(before, now))
            {
                line.ReverseCurve(); // chỉ chọn nét: ký hiệu vẫn ở phía cũ
                now = LineOf(line);
            }

            bool here = IsSource(tr, db, stamped.Handle, axis.Id, out bool gone);
            foreach (bool end in new[] { false, true })
            {
                long source = axis.MarkAt(end);
                axis.SetMarkAt(end, 0);
                if ((end ? finish : start) is BlockReference mark)
                {
                    axis.SetMarkAt(end, mark.Handle.Value);
                    copied!.Remove(mark.ObjectId);
                }
                else if (gone && Left(tr, db, source, MarkId(axis.Id, end)))
                {
                    axis.SetMarkAt(end, source);
                    FollowEnd(tr, db, axis, end, before, now);
                }
                else if ((here || gone) && source != 0 && !Alive(db, source))
                {
                    LevelAxisMarks.SetOwn(axis, context.Look, before, true); // người dùng đã xóa ký hiệu này ở nét gốc: bản chép cũng không có
                    LevelAxisMarks.SetSide(axis, context.Look, before, end, false);
                }
            }

            LevelAxisMarks.Keep(axis, context.Look, before, now);
            axis.Id = Guid.NewGuid().ToString("D");
            axis.Mark = 0;
            axis.NameText = 0;
            axis.Store(now);
            RefreshMarks(tr, db, context, line, axis);
            Register(tr, db, new[] { id });
            return true;
        }

        /// <summary>Nét <paramref name="handle"/> là nét gốc của trục <paramref name="axisId"/>, còn trên bản vẽ này; <paramref name="gone"/> = từng ở bản vẽ này nhưng đã mất. Cả hai false = dán từ bản vẽ khác.</summary>
        private static bool IsSource(Transaction tr, Database db, long handle, string axisId, out bool gone)
        {
            gone = false;
            if (!db.TryGetObjectId(new Handle(handle), out ObjectId id))
            {
                return false;
            }

            if (id.IsErased)
            {
                gone = tr.GetObject(id, OpenMode.ForRead, true) is Polyline erased && SourceOf(erased) == handle;
                return false;
            }

            return TryRead(tr, tr.GetObject(id, OpenMode.ForRead))?.Id == axisId;
        }

        /// <summary>Ký hiệu của nét gốc đã mất vẫn còn (hoặc tool đã xóa theo nét đó → đưa lại).</summary>
        private static bool Left(Transaction tr, Database db, long handle, string bimId)
        {
            if (handle == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id))
            {
                return false;
            }

            if (!id.IsErased)
            {
                return Fingerprints.Read(tr, tr.GetObject(id, OpenMode.ForRead))?.BimId == bimId;
            }

            if (EditSync.Removed(db, bimId) != id)
            {
                return false;
            }

            tr.GetObject(id, OpenMode.ForWrite, true, true).Erase(false);
            return true;
        }

        /// <summary>
        /// Ký hiệu chép cùng nét ở đầu <paramref name="end"/>: món nằm đúng chỗ theo phép đã chép nét, kể cả ký hiệu người dùng từng dời khỏi đầu nét. Nhiều bản chép → bản sát nhất. Chỉ đọc.
        /// </summary>
        private static BlockReference? CopiedMark(Transaction tr, Database db, string axisId, bool end, Segment2 before, Segment2 now, ICollection<ObjectId>? copied)
        {
            List<PlanarMap> maps = PlanarMap.Candidates(new[] { (before.Start, now.Start), (before.End, now.End) }, 0.01);
            var found = new List<(BlockReference Mark, double Off)>();
            foreach (ObjectId id in copied ?? Array.Empty<ObjectId>())
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference mark && Fingerprints.Read(tr, mark) is BimFingerprint print && print.Kind == BimKinds.LevelAxis
                    && print.BimId == MarkId(axisId, end) && print.Handle != mark.Handle.Value)
                {
                    Vector2 at = PositionOf(mark), was = WhereWas(tr, db, print, mark);
                    found.Add((mark, maps.Select(m => m.Apply(was).DistanceTo(at)).Append(at.DistanceTo(end ? now.End : now.Start)).Min()));
                }
            }

            (BlockReference Mark, double Off) best = found.OrderBy(f => f.Off).FirstOrDefault();
            return found.Count == 1 || (found.Count > 1 && best.Off <= 1) ? best.Mark : null;
        }

        /// <summary>Chỗ ký hiệu gốc đang (hoặc vừa) đứng — vân tay chỉ ghi chỗ lần tool vẽ cuối; gốc ở bản vẽ khác → theo vân tay.</summary>
        private static Vector2 WhereWas(Transaction tr, Database db, BimFingerprint print, BlockReference copy) =>
            db.TryGetObjectId(new Handle(print.Handle), out ObjectId id) && tr.GetObject(id, OpenMode.ForRead, true) is BlockReference source && source.BlockTableRecord == copy.BlockTableRecord
                ? PositionOf(source) : new Vector2(print.X, print.Y);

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

        /// <summary>Hai đầu mọi trục cos (cho luật gióng, dim ảo) — đầu theo nét hiện tại, kèm phần ký hiệu thò ra mỗi đầu (điểm kéo / nét gióng ở mép ngoài ký hiệu — 14/12).</summary>
        public static List<LevelAxisEnds> Ends(Transaction tr, IEnumerable<(ObjectId Id, LevelAxis Axis)> axes) =>
            axes.Select(a => EndsOf(tr, (Polyline)tr.GetObject(a.Id, OpenMode.ForRead), a.Axis)).ToList();

        public static LevelAxisEnds EndsOf(Transaction tr, Polyline line, LevelAxis axis) =>
            new LevelAxisEnds(axis.Id, LineOf(line), axis.StartFree, axis.EndFree, Reach(tr, line, axis, false), Reach(tr, line, axis, true));

        /// <summary>
        /// Ký hiệu cos đầu <paramref name="end"/> thò ra ngoài đầu nét bao nhiêu (mm — khung bao thật của bản chèn, kể cả chữ COS / TEN và block công ty). Không có ký hiệu / người dùng
        /// đã dời ký hiệu khỏi đầu nét (mục 29) → 0 (điểm kéo ở đầu nét). Chỉ đọc.
        /// </summary>
        public static double Reach(Transaction tr, Polyline line, LevelAxis axis, bool end)
        {
            long handle = axis.MarkAt(end);
            Database? db = line.Database;
            if (handle == 0 || db is null || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased
                || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference mark))
            {
                return 0;
            }

            Segment2 segment = LineOf(line);
            if (new Vector2(mark.Position.X, mark.Position.Y).DistanceTo(end ? segment.End : segment.Start) > Tolerance.Length)
            {
                return 0;
            }

            try
            {
                Extents3d box = mark.GeometricExtents;
                return LevelAxisDims.Reach(segment, end, new Vector2(box.MinPoint.X, box.MinPoint.Y), new Vector2(box.MaxPoint.X, box.MaxPoint.Y));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return 0; // ký hiệu rỗng / chưa có hình
            }
        }

        /// <summary>
        /// Tỷ lệ kiểu nét của nét trục cos như nét lưới trục (người dùng 14/12: "đồng bộ quy chuẩn nét của cote giống hệ trục" — <see cref="TPArch.Core.Grids.GridScales.LinetypeScale"/>
        /// theo tỷ lệ của trục) × độ giãn nét của layer. Chỉ gọi lúc vẽ, đổi tỷ lệ, hoặc một lần cho trục cũ — người dùng tự đặt tỷ lệ nét khác thì các lần sửa khác giữ (mục 29). Nét phải mở ghi.
        /// </summary>
        public static void ApplyLinetypeScale(Transaction tr, Database db, Polyline line, LevelAxis axis, ProjectSettings settings)
        {
            TPArch.Cad.AutoCAD.LayerLinetypeScales.Set(tr, line, TPArch.Core.Grids.GridScales.LinetypeScale(axis.ScaleOr(settings.DrawingScale), db.Ltscale)); // × độ giãn nét của layer (17/12)
        }

        /// <summary>
        /// ⟳ / Bảng cao độ đổi: trục bản cũ chuyển sang ký hiệu dùng chung; trục Đồng bộ dời đúng phần chênh cos (cả ký hiệu) và đổi chữ cos / tên; trục Riêng / tầng đã xóa giữ nguyên.
        /// Chỉ mở ghi trục có đổi (AGENTS mục 33). Trả số trục đã đổi.
        /// </summary>
        public static int FollowAll(Transaction tr, Database db, ProjectModel project, ProjectSettings settings)
        {
            List<(ObjectId Id, LevelAxis Axis)> all = All(tr, db);
            if (all.Count == 0)
            {
                return 0;
            }

            var context = new LevelAxisContext(settings, project, ReadLook(tr, db));
            int changed = 0;
            foreach ((ObjectId id, LevelAxis axis) in all)
            {
                bool converted = axis.Legacy;
                if (converted)
                {
                    Convert(tr, db, context, id, axis);
                }

                double shift = LevelAxisRules.Follow(axis, project.Levels, out string? name);
                if (Math.Abs(shift) < Tolerance.Length && name is null)
                {
                    if (!converted && (IsOther(DrawnScale(tr, db, axis), axis.ScaleOr(settings.DrawingScale)) || WrongLayer(tr, id, axis, settings)))
                    {
                        RefreshMarks(tr, db, context, (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true), axis, keepUserErased: true); // đổi tỷ lệ bản vẽ → ký hiệu theo cỡ mới; nét ±0.000 bản cũ → layer trục chuẩn
                        converted = true;
                    }

                    changed += converted ? 1 : 0;
                    continue;
                }

                Shift(tr, db, context, id, axis, shift, name);
                changed++;
            }

            if (context.LookChanged)
            {
                WriteLook(tr, db, context.Look);
            }

            return changed;
        }

        /// <summary>Đổi cos của trục <paramref name="shift"/> mm: nét + ký hiệu dời theo hướng "lên", đổi tên (null = giữ); cập nhật chữ ký hiệu, ghi lại dữ liệu (cos, tên, hai đầu).</summary>
        public static void Shift(Transaction tr, Database db, LevelAxisContext context, ObjectId id, LevelAxis axis, double shift, string? name)
        {
            var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true); // layer khóa vẫn dời được (⟳ không hỏng vì một layer khóa)
            if (Math.Abs(shift) >= Tolerance.Length)
            {
                Vector2 up = UpOf(line, axis) * (shift * axis.PerCos);
                Matrix3d move = Matrix3d.Displacement(new Vector3d(up.X, up.Y, 0));
                line.TransformBy(move);
                foreach (bool end in new[] { false, true })
                {
                    (Open(tr, db, axis.MarkAt(end)) as BlockReference)?.TransformBy(move); // block có thuộc tính: TransformBy để thuộc tính đi theo (mục 29)
                }

                axis.Cos += shift;
            }

            if (name != null)
            {
                axis.Name = name;
            }

            axis.Store(LineOf(line));
            RefreshMarks(tr, db, context, line, axis, keepUserErased: true);
        }

        /// <summary>Nét trục cos vừa bị xóa → xóa ký hiệu (và chữ bản cũ) đi kèm; OOPS đưa nét lại thì <see cref="BringBack"/> lấy lại đúng ký hiệu đó.</summary>
        public static void EraseParts(Transaction tr, Database db, DBObject erased)
        {
            foreach ((Entity part, string bimId) in PartsOf(tr, db, erased))
            {
                EditSync.NoteRemoved(db, bimId, part.ObjectId);
                part.Erase();
            }
        }

        /// <summary>Nét trục cos mất đi mà không phải bị xóa (EXPLODE, JOIN vào nét khác…): hình còn nguyên trên bản vẽ → ký hiệu ở lại làm block thường.</summary>
        public static void ReleaseParts(Transaction tr, Database db, DBObject gone)
        {
            foreach ((Entity part, string _) in PartsOf(tr, db, gone))
            {
                EnvelopeStore.StripData(tr, part);
            }
        }

        /// <summary>Nét OOPS đưa lại → ký hiệu tool đã xóa theo nó về đúng chỗ, đúng chữ; nét vào lại danh sách.</summary>
        public static void BringBack(Transaction tr, Database db, ObjectId id, LevelAxis axis)
        {
            foreach (bool end in new[] { false, true })
            {
                ObjectId mark = EditSync.Removed(db, MarkId(axis.Id, end));
                if (!mark.IsNull && mark.Handle.Value == axis.MarkAt(end))
                {
                    tr.GetObject(mark, OpenMode.ForWrite, true, true).Erase(false);
                }
            }

            Register(tr, db, new[] { id });
        }

        /// <summary>Nét thành polyline thường: bỏ dấu và dữ liệu trục cos (khúc thừa sau BREAK), hình giữ nguyên.</summary>
        public static void Release(Transaction tr, Polyline line)
        {
            using (var empty = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, CarrierApp)))
            {
                line.XData = empty;
            }

            EnvelopeStore.StripData(tr, line);
        }

        /// <summary>Handle nét mà dấu trên <paramref name="line"/> ghi: chính nó, hoặc nét gốc nếu là bản chép / khúc BREAK, TRIM cắt ra; không có → 0.</summary>
        public static long SourceOf(DBObject line) => Marked(line).FirstOrDefault();

        /// <summary>Handle ghi trong dấu XData: nét lúc tool ghi, rồi tới các ký hiệu của nó.</summary>
        private static List<long> Marked(DBObject line)
        {
            var handles = new List<long>();
            using (ResultBuffer? data = line.GetXDataForApplication(CarrierApp))
            {
                foreach (TypedValue value in data?.AsArray() ?? Array.Empty<TypedValue>())
                {
                    if (value.TypeCode == (short)DxfCode.ExtendedDataAsciiString && value.Value is string text
                        && long.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long handle))
                    {
                        handles.Add(handle);
                    }
                }
            }

            return handles;
        }

        /// <summary>Mã vân tay của ký hiệu ở một đầu trục.</summary>
        private static string MarkId(string axisId, bool end) => axisId + (end ? ":end" : ":start");

        /// <summary>Nét vừa mất còn để lại ký hiệu / chữ của nó trên bản vẽ. Chỉ đọc.</summary>
        public static bool HasParts(Transaction tr, Database db, DBObject gone) => PartsOf(tr, db, gone, OpenMode.ForRead).Count > 0;

        /// <summary>Ký hiệu / chữ đi kèm một nét không còn trên bản vẽ — handle đọc từ dấu XData của nét (dictionary của nét đã xóa không chắc đọc được).</summary>
        private static List<(Entity Part, string BimId)> PartsOf(Transaction tr, Database db, DBObject gone, OpenMode mode = OpenMode.ForWrite)
        {
            List<long> handles = Marked(gone);
            var parts = new List<(Entity, string)>();
            // Mục đầu = handle của chính nét lúc tool ghi: khác → nét là bản chép / dán từ bản vẽ khác (handle trỏ đối tượng khác) — không đụng gì.
            if (handles.Count == 0 || handles[0] != gone.Handle.Value)
            {
                return parts;
            }

            foreach (long handle in handles.Skip(1))
            {
                if (Alive(db, handle) && db.TryGetObjectId(new Handle(handle), out ObjectId id) && tr.GetObject(id, mode, false, true) is Entity part && (part is BlockReference || part is DBText)
                    && Fingerprints.Read(tr, part) is BimFingerprint print && (print.Kind == BimKinds.LevelAxis || print.Kind == BimKinds.LevelMark))
                {
                    parts.Add((part, print.BimId));
                }
            }

            return parts;
        }

        /// <summary>
        /// Dấu nét trục cos (XData: cờ + handle chính nét + handle ký hiệu đầu / cuối + ký hiệu / chữ bản cũ) — bộ đồng bộ nhận ra bằng XData, không mở dictionary; nét bị xóa vẫn đọc được handle.
        /// </summary>
        public static void MarkCarrier(Transaction tr, Entity entity, LevelAxis axis)
        {
            SymbolTables.EnsureRegApp(tr, entity.Database, CarrierApp);
            var values = new List<TypedValue>
            {
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, CarrierApp),
                new TypedValue((int)DxfCode.ExtendedDataInteger16, 1),
            };
            values.AddRange(new[] { entity.Handle.Value }.Concat(new[] { axis.StartMark, axis.EndMark, axis.Mark, axis.NameText }.Where(h => h != 0))
                .Select(h => new TypedValue((int)DxfCode.ExtendedDataAsciiString, h.ToString("X", CultureInfo.InvariantCulture))));
            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                entity.XData = buffer;
            }
        }

        public static bool IsCarrier(DBObject? obj)
        {
            if (!(obj is Polyline))
            {
                return false;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(CarrierApp))
            {
                return data != null;
            }
        }

        /// <summary>Tầm "gần bộ" theo ngang (mm) ở tỷ lệ 1/100 — nới theo tỷ lệ ký hiệu (như tầm bóng của trục đơn).</summary>
        public const double ReachAt100 = 2000;

        /// <summary>Tầm gần bộ của trục theo tỷ lệ ký hiệu của nó.</summary>
        public static double ReachOf(LevelAxis axis, double drawingScale) => ReachAt100 * axis.ScaleOr(drawingScale) / 100;

        /// <summary>
        /// Các trục cos cùng bộ với <paramref name="id"/> (gồm cả nó; Core <see cref="LevelSets.Members"/>): cùng phương vẽ, cùng ±0.000, chồng theo X — tầm nới theo tỷ lệ ký hiệu
        /// của trục. Trục <paramref name="id"/> trả đúng bản <paramref name="axis"/> đang sửa. Chỉ đọc.
        /// </summary>
        public static List<(ObjectId Id, LevelAxis Axis)> SetOf(Transaction tr, Database db, ObjectId id, LevelAxis axis, double drawingScale)
        {
            List<(ObjectId Id, LevelAxis Axis, LevelLine Line)> lines = FrameLines(tr, db, axis.Frame);
            int index = lines.FindIndex(l => l.Id == id);
            if (index < 0)
            {
                return new List<(ObjectId, LevelAxis)> { (id, axis) };
            }

            lines[index] = (id, axis, LevelSets.Line(LineOf((Polyline)tr.GetObject(id, OpenMode.ForRead)), axis, axis.Cos));
            return LevelSets.Members(lines.Select(l => l.Line).ToList(), index, ReachOf(axis, drawingScale)).Select(i => (lines[i].Id, lines[i].Axis)).ToList();
        }

        /// <summary>Mọi trục cos cùng phương <paramref name="angle"/> (<see cref="LevelAxis.Frame"/>) → nét trong hệ phương vẽ (cos = cos ĐANG VẼ của nét, khớp cao Y). Chỉ đọc.</summary>
        public static List<(ObjectId Id, LevelAxis Axis, LevelLine Line)> FrameLines(Transaction tr, Database db, double angle)
        {
            var result = new List<(ObjectId, LevelAxis, LevelLine)>();
            foreach ((ObjectId id, LevelAxis axis) in All(tr, db))
            {
                if (LevelSets.SameAngle(axis.Frame, angle) && tr.GetObject(id, OpenMode.ForRead) is Polyline line)
                {
                    result.Add((id, axis, LevelSets.Line(LineOf(line), axis.Cos, angle, axis.PerCos)));
                }
            }

            return result;
        }

        /// <summary>
        /// Hướng "lên" theo hình nét HIỆN TẠI (người dùng xoay / lật nét bằng ROTATE / MIRROR — mục 29): vuông góc với nét, cùng phía với hướng lúc vẽ. Nét suy biến → hướng lúc vẽ.
        /// </summary>
        public static Vector2 UpOf(Polyline line, LevelAxis axis)
        {
            Segment2 s = LineOf(line);
            Vector2 d = s.End - s.Start;
            if (d.Length > Tolerance.Length)
            {
                Vector2 n = new Vector2(-d.Y, d.X) / d.Length;
                return n.Dot(axis.Up) < 0 ? n * -1 : n;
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

        /// <summary>Layer chuẩn cho vai trò ký hiệu / chữ — cùng layer với bộ triển khai (<see cref="RoleLayers"/>).</summary>
        private static ObjectId StandardLayer(Transaction tr, Database db, ProjectSettings settings, string role) => RoleLayers.Ensure(tr, db, settings, role);
    }

    /// <summary>Đầu vào chung khi vẽ ký hiệu trục cos trong một giao dịch (đọc một lần cho cả lệnh — AGENTS mục 33).</summary>
    internal sealed class LevelAxisContext
    {
        public LevelAxisContext(ProjectSettings settings, ProjectModel project, LevelAxisLook look)
        {
            Settings = settings;
            Project = project;
            Look = look;
        }

        public ProjectSettings Settings { get; }

        public ProjectModel Project { get; }

        public LevelAxisLook Look { get; }

        /// <summary>Luật chung vừa đổi (bên gọi ghi lại <see cref="Look"/>).</summary>
        public bool LookChanged { get; set; }
    }
}
