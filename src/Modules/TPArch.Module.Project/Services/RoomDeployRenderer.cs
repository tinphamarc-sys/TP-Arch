using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>Dữ liệu mô hình đã gom cho một bộ triển khai (toạ độ mô hình = toạ độ lưới chứa phòng, không lưới = toạ độ thật).</summary>
    internal sealed class RoomDeploySource
    {
        public Room Room { get; set; } = null!;

        public RoomDeployInput Input { get; set; } = null!;

        public PlacedGrid? Grid { get; set; }

        public List<(string Id, string Name)> Templates { get; set; } = new List<(string Id, string Name)>();

        public List<ViewTemplate> TemplateList { get; set; } = new List<ViewTemplate>();

        /// <summary>Đồ nội thất → định nghĩa block để chèn lại trên mặt bằng triển khai.</summary>
        public Dictionary<string, ObjectId> FurnitureBlocks { get; } = new Dictionary<string, ObjectId>(StringComparer.Ordinal);

        /// <summary>
        /// Block nhóm đã đóng của tầng phòng (ADR-0022 B4): nhóm (TUONG / TRUC / VATDUNG) → định nghĩa để chèn (đang mở sửa → bản chụp hình cũ; Lưu trỏ lại block thật).
        /// </summary>
        public Dictionary<string, ObjectId> GroupBlocks { get; } = new Dictionary<string, ObjectId>(StringComparer.Ordinal);

        /// <summary>Tên block nhóm theo nhóm — vào dấu nguồn (đóng / trả block tầng → bộ vẽ lại).</summary>
        public SortedDictionary<string, string> GroupNames { get; } = new SortedDictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Xref đã chuẩn hóa có tường quanh phòng (X5): tên block xref → bản chèn + cấu kiện (toạ độ file tổng). Mặt bằng = bản chèn xref cắt theo đường bao.</summary>
        public Dictionary<string, XrefModel> Xrefs { get; } = new Dictionary<string, XrefModel>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Nền đối tác (spec partner-base): thiết lập layer + dấu nội dung nét đối tác; null = phòng thường.</summary>
        public PartnerBaseSettings? Partner { get; set; }

        public double ModelAngle => Grid?.Angle ?? 0;

        public Vector2 ToModel(Vector2 world) => Grid is null ? world : ViewRendererMath.ToLocal(world, Grid.Origin, Grid.Angle);

        public Vector2 ToWorld(Vector2 model) => Grid is null ? model : ViewRendererMath.ToWorld(model, Grid.Origin, Grid.Angle);
    }

    /// <summary>Bộ triển khai cần gì sau lệnh (<see cref="ViewRenderer.CheckDeploy"/>).</summary>
    internal enum DeployDirt
    {
        /// <summary>Không cần gì.</summary>
        None,

        /// <summary>Chỉ chữ ghi chú bị dời → nối lại leader tại chỗ.</summary>
        NotesOnly,

        /// <summary>Vẽ lại bộ (nguồn đổi, neo dời, ký hiệu đổi…).</summary>
        Full,
    }

    internal static class ViewRendererMath
    {
        public static Vector2 ToLocal(Vector2 p, Vector2 origin, double angle)
        {
            Vector2 d = p - origin;
            double c = Math.Cos(-angle);
            double s = Math.Sin(-angle);
            return new Vector2((d.X * c) - (d.Y * s), (d.X * s) + (d.Y * c));
        }

        public static Vector2 ToWorld(Vector2 p, Vector2 origin, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return origin + new Vector2((p.X * c) - (p.Y * s), (p.X * s) + (p.Y * c));
        }
    }

    /// <summary>
    /// Thẻ nguồn trên đối tượng rời của bộ triển khai (TK6, ADR-0016): XData <see cref="DeployTag.App"/>. Dùng chung cho vẽ, ⟳, bộ lọc chép (trích đoạn / kịch bản) và bộ
    /// theo dõi chọn.
    /// </summary>
    internal static class DeployRepresentation
    {
        public static DeployTag? Read(DBObject obj) => DeployTags.Read(obj);

        public static bool IsRepresentation(DBObject obj) => Read(obj) != null;

        public static void Write(Entity entity, DeployTag tag)
        {
            var values = new List<TypedValue> { new TypedValue((int)DxfCode.ExtendedDataRegAppName, DeployTag.App) };
            values.AddRange(tag.ToValues().Select(v => new TypedValue((int)DxfCode.ExtendedDataAsciiString, v ?? string.Empty)));
            using (var buffer = new ResultBuffer(values.ToArray()))
            {
                entity.XData = buffer;
            }
        }

        /// <summary>Vân tay hình học hiện tại (để biết người dùng đã sửa tay chưa).</summary>
        public static string Fingerprint(Entity entity) => Fingerprint(entity, Vector2.Zero);

        /// <summary>
        /// Vân tay của <paramref name="entity"/> như khi nằm lùi <paramref name="shift"/> (mọi toạ độ trừ <paramref name="shift"/>) — bộ vừa dán sang chỗ khác (08/12): so với vân tay lúc
        /// vẽ để biết nét nào đã sửa tay trước khi chép.
        /// </summary>
        public static string Fingerprint(Entity entity, Vector2 shift)
        {
            var numbers = new List<double>();
            string? text = null;
            void Point(double x, double y)
            {
                numbers.Add(x - shift.X);
                numbers.Add(y - shift.Y);
            }

            switch (entity)
            {
                case Line line:
                    Point(line.StartPoint.X, line.StartPoint.Y);
                    Point(line.EndPoint.X, line.EndPoint.Y);
                    break;
                case Circle circle:
                    Point(circle.Center.X, circle.Center.Y);
                    numbers.Add(circle.Radius);
                    break;
                case DBText dbText:
                    // Canh trái + chân dòng (chữ ghi chú cột trái): AutoCAD đặt bằng Position, AlignmentPoint không dùng → đọc Position (dời chữ = sửa tay).
                    Point3d textAt = dbText.HorizontalMode == TextHorizontalMode.TextLeft && dbText.VerticalMode == TextVerticalMode.TextBase ? dbText.Position : dbText.AlignmentPoint;
                    Point(textAt.X, textAt.Y);
                    numbers.AddRange(new[] { dbText.Height, dbText.Rotation });
                    text = dbText.TextString;
                    break;
                case Polyline polyline:
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        Point2d p = polyline.GetPoint2dAt(i);
                        Point(p.X, p.Y);
                        numbers.Add(polyline.GetBulgeAt(i));
                    }

                    break;
                case MLeader mleader:
                    try
                    {
                        // Mọi đỉnh (chấm, điểm gãy) + đầu mũi tên: kéo grip điểm gãy / đổi đầu bằng Properties = sửa tay → ⟳ giữ (AGENTS.md mục 29).
                        foreach (object cluster in mleader.GetLeaderIndexes())
                        {
                            foreach (object line in mleader.GetLeaderLineIndexes((int)cluster))
                            {
                                for (int i = 0; i < mleader.VerticesCount((int)line); i++)
                                {
                                    Point3d p = mleader.GetVertex((int)line, i);
                                    Point(p.X, p.Y);
                                }
                            }
                        }

                        if (mleader.ContentType == ContentType.MTextContent)
                        {
                            Point(mleader.TextLocation.X, mleader.TextLocation.Y);
                            using (MText content = mleader.MText)
                            {
                                text = content?.Text + "|" + mleader.ArrowSymbolId.Handle.ToString(); // sửa chữ ghi chú = sửa tay
                            }
                        }
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        text = "mleader?"; // đối tác đổi loại nội dung / leader hỏng → coi như sửa tay, không làm hỏng cả lần vẽ
                    }

                    break;
                case Leader leader:
                    for (int i = 0; i < leader.NumVertices; i++)
                    {
                        Point3d p = leader.VertexAt(i);
                        Point(p.X, p.Y);
                    }

                    numbers.AddRange(new[] { leader.Dimasz, leader.HasArrowHead ? 1.0 : 0.0 });
                    text = leader.DimensionStyleName + "|" + leader.Dimldrblk.Handle.ToString(); // đổi kiểu dim / đầu mũi tên bằng Properties = sửa tay → ⟳ giữ
                    break;
                case RotatedDimension dim:
                    Point(dim.XLine1Point.X, dim.XLine1Point.Y);
                    Point(dim.XLine2Point.X, dim.XLine2Point.Y);
                    Point(dim.DimLinePoint.X, dim.DimLinePoint.Y);
                    text = dim.DimensionText;
                    break;
                case BlockReference reference:
                    Point(reference.Position.X, reference.Position.Y);
                    numbers.AddRange(new[] { reference.Rotation, reference.ScaleFactors.X, reference.ScaleFactors.Y });
                    var values = new List<string>();
                    foreach (ObjectId attributeId in reference.AttributeCollection)
                    {
                        if (!attributeId.IsErased && attributeId.GetObject(OpenMode.ForRead) is AttributeReference attribute)
                        {
                            values.Add(attribute.Tag + "=" + attribute.TextString); // sửa chữ thuộc tính = sửa tay → ⟳ giữ
                        }
                    }

                    text = string.Join("|", values);
                    break;
                default:
                    try
                    {
                        Extents3d e = entity.GeometricExtents;
                        Point(e.MinPoint.X, e.MinPoint.Y);
                        Point(e.MaxPoint.X, e.MaxPoint.Y);
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // Không có khung bao (hatch rỗng): chỉ theo loại + layer.
                    }

                    break;
            }

            return DeployFingerprint.Of(entity.GetType().Name, entity.Layer, numbers, text);
        }
    }

    /// <summary>
    /// Bộ triển khai phòng (TK2; làm lại TK6, ADR-0016 — người dùng 02/11: "không đóng toàn bộ thành một block"): block NEO nhỏ <c>TPA_TK_PHONG_…</c> (tên mặt bằng, giữ dữ
    /// liệu <c>tpa.roomdeploy</c> + handle các nét) + các ĐỐI TƯỢNG RỜI ở cùng không gian (Line / Polyline / Hatch / Dimension / chữ / ký hiệu cos / block đồ nội thất), mỗi đối
    /// tượng có thẻ nguồn XData (<see cref="DeployRepresentation"/>). ⟳: xóa nét chưa sửa + vẽ lại; nét người dùng đã sửa tay → giữ. Hình học ở Core
    /// <see cref="RoomDeployRules"/> (cùng nguồn với ô xem trước).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Thẻ nguồn của bản chèn block nhóm trong mặt bằng triển khai (ADR-0022 B4).</summary>
        internal const string GroupSourceKind = "group";

        private const string DeployComment = ViewReader.RoomDeployAnchorComment;

        /// <summary>Thực thể vừa thêm (để gắn thẻ ký hiệu nhiều nét như ký hiệu cos); null = không ghi.</summary>
        private List<Entity>? _capture;

        /// <summary>Dựng hình của bộ từ dữ liệu đã gom.</summary>
        internal RoomDeployDrawing BuildDeploy(RoomDeploySource source, RoomDeploy deploy)
        {
            // Chỗ ký hiệu hướng nhìn đã dời: toạ độ thật → toạ độ lưới của bộ (cùng hệ với cạnh phòng — trước 25/11 so lệch hệ → đường cắt kẹp sát mép khi lưới không ở 0,0).
            // Chưa dời → cắt qua chỗ tool SẼ đặt ký hiệu (27/11), không còn cắt giữa phòng trong khi ký hiệu nằm chỗ khác.
            source.Input.CutPoint = PlannedElev(deploy, source) is Vector2 elev ? source.ToModel(elev) : (Vector2?)null;
            return RoomDeployRules.Build(source.Input, deploy, source.Templates, _settings.PaperTextHeightMm);
        }

        /// <summary>Tạo bộ: gốc hình (điểm cục bộ 0,0 của mặt bằng = tâm phòng) đặt tại <paramref name="origin"/>.</summary>
        public ObjectId CreateRoomDeploy(RoomDeploy deploy, Vector2 origin)
        {
            RoomDeploySource? source = ReadDeploySource(deploy);
            if (source is null)
            {
                return ObjectId.Null;
            }

            if (source.Partner != null)
            {
                PartnerBaseReader.EnsureBlock(_tr, _db, source.Partner, _base); // nền đối tác đổi → chép lại block nền, kể cả khi bản chèn nền đã bị dời tay (giữ)
            }

            RoomDeployDrawing drawing = BuildDeploy(source, deploy);
            Remember(deploy, drawing);
            deploy.SheetLayout = RoomDeployRules.SheetPlaces(drawing, deploy, origin); // khung tên đi theo hình (B6b)
            Vector2 anchorLocal = AnchorLocal(drawing);
            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(RoomDeployStorage.BlockPrefix, deploy.Id), DeployComment);
            Dictionary<string, string> values = FillAnchor((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), drawing, deploy);
            Vector2 at = origin + anchorLocal;
            var reference = new BlockReference(at.ToPoint3d(), blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = DeployLayer(DeployLayers.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            ToolBlocks.SetAttributes(_tr, reference, values);
            RememberDrawingSlots(deploy, drawing, source);
            BeginItemBook(null, discardEdits: true);
            deploy.Handles = DrawLoose(drawing, deploy, origin, reference.OwnerId, new Dictionary<string, long>(), source);
            deploy.Handles.AddRange(DrawMarkup(deploy, source, reference.OwnerId, new Dictionary<string, long>()));
            EndItemBook(deploy, deploy.Handles, new Dictionary<string, long>());
            Stamp(deploy, at, source);
            EnvelopeStore.Write(_tr, reference, RoomDeployStorage.Serializer.Wrap(deploy));
            return id;
        }

        /// <summary>
        /// Vẽ lại tại chỗ neo (dời neo → cả bộ dời). Nét người dùng sửa tay (vân tay khác) được giữ, trừ khi <paramref name="discardEdits"/>. Bộ cũ (một block — TK2) tự chuyển
        /// sang neo + nét rời. Phòng đã xóa → giữ hình cũ + cảnh báo.
        /// </summary>
        /// <param name="discardBorder">Người dùng vừa đổi chính viền (kiểu nét đứt, tỷ lệ khung) → viền dời / sửa tay vẽ lại theo cái mới; nét sửa tay khác vẫn giữ.</param>
        public bool UpdateRoomDeploy(BlockReference reference, RoomDeploy deploy, bool discardEdits = false, bool discardBorder = false)
        {
            // Bộ dán từ bản vẽ khác mà bộ theo dõi chưa nhận → nhận tại chỗ dán trước (không vẽ lại theo toạ độ bản vẽ cũ — 09/12); xong mà không còn gì đổi → thôi.
            if (AdoptMissedPaste(reference, deploy))
            {
                PastedSets++;
                if (!NeedsDeployUpdate(reference, deploy))
                {
                    return false;
                }
            }

            if (IsEmptyCopy(deploy))
            {
                reference.Erase();
                return false;
            }

            var timer = new RedrawTimer();
            RoomDeploySource? source = ReadDeploySource(deploy);
            if (source is null)
            {
                return false;
            }

            timer.Step("doc");

            // Nét len / phào người dùng sửa / vẽ trên mặt bằng (spec "Len / phào tùy chỉnh") → dữ liệu phòng TRƯỚC khi dựng hình; đổi → đọc lại nguồn.
            if (!discardEdits && AdoptFinishRuns(deploy, source, write: true) && ReadDeploySource(deploy) is RoomDeploySource fresh)
            {
                source = fresh;
            }

            if (source.Partner != null)
            {
                PartnerBaseReader.EnsureBlock(_tr, _db, source.Partner, _base); // nền đối tác đổi → chép lại block nền, kể cả khi bản chèn nền đã bị dời tay (giữ)
            }

            // Ký hiệu mặt bằng gốc bị dời / sửa chữ → nhớ (chỗ, số trích đoạn, TÊN MẶT CẮT) TRƯỚC khi dựng hình, rồi vẽ lại ở chỗ mới (V3).
            AdoptMarkup(deploy, discardEdits);
            if (!discardEdits)
            {
                AdoptDrawingElevMove(deploy, source); // dời ký hiệu hướng nhìn trên MẶT BẰNG TRIỂN KHAI → mặt cắt cắt lại, ký hiệu mặt bằng gốc cùng về chỗ đó (R4)
            }

            AdoptRenames(reference, deploy); // mặt cắt đổi tên → đổi khóa hình trước khi dựng (24/12): hình, khung, nét sửa tay ở yên chỗ cũ
            timer.Step("docNet");
            RoomDeployDrawing drawing = BuildDeploy(source, deploy);
            timer.Step("dung");
            Remember(deploy, drawing);
            Vector2 anchorLocal = AnchorLocal(drawing);
            var anchorAt = new Vector2(reference.Position.X, reference.Position.Y);

            // Bố cục do người dùng sắp (24/11, AGENTS.md mục 29): neo chỉ kéo MẶT BẰNG, hình khác đứng yên; hình bị dời nguyên → ghi độ dời riêng, vẽ lại ở chỗ mới.
            // Chạy cả khi "Vẽ lại cả nét sửa tay": bố cục không phải nét sửa tay.
            (Vector2 anchorExtra, Dictionary<string, Vector2> movedViews) = DeployViewShifts.Apply(deploy, drawing.Views[0].Key,
                anchorAt - new Vector2(deploy.AnchorX, deploy.AnchorY), ViewMoves(deploy, drawing), drawing.Views.Select(v => v.Key));
            if (anchorExtra.Length > 0)
            {
                reference.TransformBy(Matrix3d.Displacement(new Vector3d(anchorExtra.X, anchorExtra.Y, 0))); // nét mặt bằng dời mà neo chưa theo → neo theo
                anchorAt += anchorExtra;
            }

            Vector2 origin = anchorAt - anchorLocal;
            deploy.SheetLayout = RoomDeployRules.SheetPlaces(drawing, deploy, origin); // khung tên đi theo hình (B6b) — lệnh đồng bộ khung sau giao dịch
            if (discardEdits)
            {
                // "Vẽ lại cả nét sửa tay" → cả block mặt cắt đã sửa tay của bộ cũng dựng lại (B5).
                foreach ((ObjectId _, GroupBlockData data) in GroupBlockSpaces.SectionDefinitions(_tr, _db).Where(d => d.Data.DeployId == deploy.Id))
                {
                    RebuildSections.Add(SectionKey(deploy.Id, data.ViewKey));
                }
            }

            RememberDrawingSlots(deploy, drawing, source);
            _pool.Clear();
            _reusedCount = 0;
            BeginItemBook(deploy, discardEdits);
            var owned = new HashSet<long>(deploy.Handles);
            timer.Step("doi");
            Dictionary<string, long> kept = RemoveLoose(deploy, discardEdits, discardBorder, movedViews);
            timer.Step("xoa");
            int replaced = DropReplacedEdits(drawing, kept, source);
            if (replaced > 0)
            {
                Warnings.Add($"{RoomDeployRules.RoomTitle(source.Room, deploy)}: mặt bằng nay là bản chèn block tầng — bỏ {replaced} nét tường / đồ đã sửa tay (sửa trong block tầng).");
            }

            Dictionary<string, Autodesk.AutoCAD.Geometry.Vector3d> moved = ToolBlocks.MovedAttributes(_tr, reference); // tên / tỷ lệ người dùng dời riêng → giữ (24/11)

            // Bộ cũ (TK2: cả bộ trong block) hoặc block dùng chung → block neo riêng, sạch.
            var current = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (ToolBlocks.CountTopLevelReferences(_tr, current) <= 1)
            {
                current.UpgradeOpen();
                ClearDetail(current);
            }

            ObjectId blockId = ToolBlocks.Prepare(_tr, _db, reference, SymbolObjects.BlockName(RoomDeployStorage.BlockPrefix, deploy.Id),
                RoomDeployStorage.BlockPrefix, DeployComment, ignoreNestedCopies: true);
            Dictionary<string, string> values = FillAnchor((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), drawing, deploy);
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            ToolBlocks.SetAttributes(_tr, reference, values, moved);
            timer.Step("neo");
            List<long> handles;
            _movedViews = movedViews;
            _dimOwned = owned;
            try
            {
                handles = DrawLoose(drawing, deploy, origin, reference.OwnerId, kept, source);
            }
            finally
            {
                _movedViews = null;
                _dimOwned = null;
            }

            timer.Step("ve");
            RefreshKeptNoteTexts(kept);
            RefreshKeptDrawingElev(deploy, kept);
            RefreshKeptRoomTags(source.Input.Room, deploy, kept);
            MarkUnhandledSections(deploy);
            timer.Step("sauVe");
            EraseUnused(); // đối tượng cũ không còn món nào trùng
            handles.AddRange(DrawMarkup(deploy, source, reference.OwnerId, kept));
            timer.Step("kyHieu");

            // Mã cố định (16/12, spec deploy-precision): nét sửa tay chỉ chặn ĐÚNG món của nó; món không còn (nguồn đổi / khóa thứ tự cũ) → bỏ, báo số.
            string title = RoomDeployRules.RoomTitle(source.Room, deploy);
            int obsolete = DropObsoleteEdits(kept);
            if (obsolete > 0)
            {
                Warnings.Add($"{title}: bỏ {obsolete} nét sửa tay cũ (hình đã đổi theo mô hình — Ctrl+Z để lấy lại).");
            }

            int keptLines = kept.Keys.Count(k => !k.Contains("/N/")); // ghi chú vật liệu dời tay = bình thường (vẫn đi theo mô hình), không báo
            if (keptLines > 0)
            {
                Warnings.Add($"{title}: giữ {keptLines} nét đã sửa tay (Thiết lập bộ › \"Vẽ lại cả nét sửa tay\" để bỏ).");
            }

            handles.AddRange(kept.Values);
            owned.UnionWith(handles);
            int strays = EraseStrays(deploy, owned);
            timer.Step("don");
            EndItemBook(deploy, handles, kept);
            deploy.Handles = handles;
            Stamp(deploy, anchorAt, source);
            EnvelopeStore.Write(_tr, reference, RoomDeployStorage.Serializer.Wrap(deploy));
            reference.RecordGraphicsModified(true);
            timer.Step("luu");
            timer.Log($"Vẽ lại bộ \"{deploy.Title}\" ({handles.Count} đối tượng, giữ nguyên {_reusedCount}, bỏ sửa tay cũ {obsolete}, dọn bản trùng {strays}, nhớ xóa {deploy.RemovedKeys.Count}, nhường dim tay {_userDimSkips})");
            return true;
        }

        /// <summary>Bộ này cần vẽ lại chưa: neo bị dời hoặc dữ liệu nguồn (phòng, tường, cửa, dầm…) đổi so với lúc vẽ. Chỉ đọc.</summary>
        internal bool NeedsDeployUpdate(BlockReference reference, RoomDeploy deploy) => CheckDeploy(reference, deploy, modelUnchanged: false) != DeployDirt.None;

        /// <summary>
        /// Bộ cần gì sau lệnh (người dùng 13/12: "chỉ 1 thao tác nhỏ thì cả bản vẽ bị vẽ lại nên rất lag"): <see cref="DeployDirt.NotesOnly"/> = chỉ chữ ghi chú bị dời → nối lại
        /// leader tại chỗ (<see cref="ReconnectNotes"/>), không dựng lại cả bộ; <see cref="DeployDirt.Full"/> = vẽ lại bộ. <paramref name="modelUnchanged"/> = lệnh vừa rồi chỉ đụng nét
        /// của bộ triển khai (bộ theo dõi đã xét) → bỏ bước đọc nguồn (phòng, tường, xref… — bước đắt nhất). Chỉ đọc.
        /// </summary>
        internal DeployDirt CheckDeploy(BlockReference reference, RoomDeploy deploy, bool modelUnchanged)
        {
            long mark = PerfStats.Now;
            if (Math.Abs(reference.Position.X - deploy.AnchorX) > 0.5 || Math.Abs(reference.Position.Y - deploy.AnchorY) > 0.5 || IsEmptyCopy(deploy))
            {
                return DeployDirt.Full;
            }

            Stats?.Add("neo", ref mark);
            if (!modelUnchanged)
            {
                var warnings = Warnings.Count;
                RoomDeploySource? source = ReadDeploySource(deploy);
                Warnings.RemoveRange(warnings, Warnings.Count - warnings);
                Stats?.Add("nguon", ref mark);
                if (source is null)
                {
                    return DeployDirt.None; // phòng đã xóa → không vẽ lại được → không báo cần (tránh gửi ⟳ lặp sau mỗi lệnh)
                }

                bool hashDiffers = !string.Equals(SourceHash(source) + RoomDeployRules.CutKey(deploy), deploy.SourceHash, StringComparison.Ordinal);
                Stats?.Add("dau", ref mark);
                if (hashDiffers || AdoptFinishRuns(deploy, source, write: false)) // nét len / phào trên mặt bằng bị sửa / vẽ thêm
                {
                    Stats?.Add("lenPhao", ref mark);
                    return DeployDirt.Full;
                }

                Stats?.Add("lenPhao", ref mark);
            }

            bool markup = MarkupChanged(deploy);
            Stats?.Add("kyHieu", ref mark);
            if (markup || HasUnseenSectionEdits(deploy))
            {
                Stats?.Add("matCat", ref mark);
                return DeployDirt.Full;
            }

            Stats?.Add("matCat", ref mark);
            bool notes = NotesDisconnected(deploy);
            Stats?.Add("ghiChu", ref mark);
            return notes ? DeployDirt.NotesOnly : DeployDirt.None; // chữ ghi chú bị dời → nối lại leader ngay sau lệnh (như ký hiệu trích đoạn)
        }

        /// <summary>Đo từng bước của <see cref="CheckDeploy"/> (lệnh <c>TPA_PERF</c>); null = không đo.</summary>
        internal PerfStats? Stats { get; set; }

        /// <summary>Gốc hình → chỗ đặt neo: tâm tên mặt bằng (đã xếp chỗ); không có tên → góc trái dưới mặt bằng.</summary>
        internal static Vector2 AnchorLocal(RoomDeployDrawing drawing)
        {
            RoomViewDrawing plan = drawing.Views[0];
            return plan.TitleBlock is DeployTitle title ? title.Center + plan.Offset : plan.PlacedMin;
        }

        private static void Remember(RoomDeploy deploy, RoomDeployDrawing drawing)
        {
            deploy.Elevations = drawing.Elevations.Select(e => e.Clone()).ToList();
            DeployMarkupRules.RememberDrawingElevation(deploy.Markup, drawing.Views[0]); // dời ký hiệu trên mặt bằng triển khai → biết chỗ thật mới (R4)
            if (deploy.AutoScale)
            {
                deploy.Scale = drawing.Scale;
            }
        }

        private void Stamp(RoomDeploy deploy, Vector2 anchorAt, RoomDeploySource source)
        {
            deploy.AnchorX = anchorAt.X;
            deploy.AnchorY = anchorAt.Y;
            deploy.SourceHash = SourceHash(source) + RoomDeployRules.CutKey(deploy); // dời ký hiệu hướng nhìn (đã ghim) → mặt cắt cắt lại (R4)
            deploy.Sources = SourceIds(source);
        }

        /// <summary>Neo: tên mặt bằng (thuộc tính TEN_BAN_VE / TY_LE — đối tác sửa được) đặt tại gốc block; tắt tên → vòng tròn nhỏ.</summary>
        private Dictionary<string, string> FillAnchor(BlockTableRecord block, RoomDeployDrawing drawing, RoomDeploy deploy)
        {
            if (deploy.AnchorHidden)
            {
                FillHiddenAnchor(block, drawing.Scale);
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            ObjectId layer = DeployLayer(DeployLayers.Text);
            RoomViewDrawing plan = drawing.Views[0];
            if (plan.TitleBlock is DeployTitle title)
            {
                AddAttribute(block, SymbolAttributeTags.Title, "Tên bản vẽ", Vector2.Zero, title.Height, layer, centered: true);
                AddAttribute(block, SymbolAttributeTags.Scale, "Tỷ lệ (vd. TL 1:50)", title.ScaleCenter - title.Center, title.ScaleHeight, layer, centered: true);
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    [SymbolAttributeTags.Title] = title.Text,
                    [SymbolAttributeTags.Scale] = title.ScaleText,
                };
            }

            Add(block, new Circle(Point3d.Origin, Vector3d.ZAxis, _settings.PaperTextHeightMm * drawing.Scale * 0.3), layer);
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Xóa các nét cũ của bộ; nét đã sửa tay (vân tay khác) → giữ, trả khóa → handle.</summary>
        private Dictionary<string, long> RemoveLoose(RoomDeploy deploy, bool discardEdits, bool discardBorder = false, IReadOnlyDictionary<string, Vector2>? movedViews = null)
        {
            var kept = new Dictionary<string, long>(StringComparer.Ordinal);
            Dictionary<long, string>? book = discardEdits ? null : DeployItemKeys.ReadBook(deploy.ItemKeys);
            foreach (long handle in deploy.Handles)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
                {
                    NoteRemoved(book, handle); // người dùng xóa món của bộ → nhớ, không vẽ lại (spec deploy-precision P5-D)
                    continue;
                }

                if (!(_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity))
                {
                    continue;
                }

                DeployTag? tag = DeployRepresentation.Read(entity);
                if (tag is null || tag.DeployId != deploy.Id || !IsLoose(entity))
                {
                    continue; // không phải nét của bộ này (đã đổi / dán từ chỗ khác), hoặc nét TRONG định nghĩa block (bản vẽ bị lỗi trước 08/11) — không xóa
                }

                // Mọi nét sửa tay (kể cả viền mặt bằng) giữ — người dùng 24/11: tự do dời, tool không tự phục hồi. Hình bị dời nguyên (movedViews): nét CHỈ bị dời → vẽ lại ở
                // chỗ mới của hình (vẫn cập nhật theo mô hình); nét còn sửa khác (chữ, layer…) → giữ, điểm mốc dời theo để lần sau còn nhận ra dời nguyên.
                string fingerprint = DeployRepresentation.Fingerprint(entity);
                bool edited = tag.Fingerprint != fingerprint && !(entity is MLeader && tag.Key.Contains("/N/")); // ghi chú Multileader của bản trước 25/11 → thay bằng Leader + chữ
                if (edited && tag.SourceKind == DeployMarkupRules.SourceKind && entity is BlockReference && !MovedFromRef(entity, tag))
                {
                    edited = false; // ký hiệu hướng nhìn của trích đoạn chỉ đổi chữ: tên mặt cắt đã nhận vào dữ liệu (AdoptMarkup) → vẽ lại theo tên / mẫu mới; dời tay thì giữ
                }
                if (edited && movedViews != null && movedViews.TryGetValue(tag.View, out Vector2 viewMove))
                {
                    if (DeployRepresentation.Fingerprint(entity, viewMove) == tag.Fingerprint)
                    {
                        // Chỉ dời theo hình → không phải sửa tay. Để dành ĐÚNG CHỖ người dùng dời tới: món mới y hệt (cùng đầu vào, gốc hình mới = gốc cũ + độ dời) → giữ nguyên,
                        // không xóa / tạo lại (người dùng 13/12: dời nguyên mặt cắt thì cả hình kể cả hatch vẽ lại — lag); không thì EraseUnused xóa.
                        if (!Pool(handle, tag, viewMove))
                        {
                            _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                        }

                        continue;
                    }

                    if (tag.Ref is Vector2 at)
                    {
                        DeployRepresentation.Write((Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true), tag.WithRef(at + viewMove));
                    }
                }

                // Nét len / phào trên mặt bằng: sửa tay đã đọc vào dữ liệu phòng (AdoptFinishRuns) → luôn vẽ lại theo dữ liệu, không giữ (không nét trùng).
                if (!discardEdits && !(discardBorder && tag.SourceKind == RoomDeployRules.BorderSourceKind) && edited && !kept.ContainsKey(tag.Key)
                    && tag.SourceKind != DeployParts.WallFinish && !(tag.SourceKind == DeployParts.CeilingPlan && entity is Curve)) // nét trần mặt bằng cũng vậy (chữ cao trần dời tay thì giữ)
                {
                    kept[tag.Key] = handle;
                    continue;
                }

                if (tag.Fingerprint == fingerprint && Pool(handle, tag))
                {
                    continue; // chưa ai sửa: chờ xem món mới có y hệt không (EraseUnused xóa phần thừa)
                }

                _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase(); // cả nét trên layer khóa (V4b: nét đứt có thể ở layer người dùng chọn)
            }

            return kept;
        }

        /// <summary>
        /// Người dùng đã dời NGUYÊN hình nào (trước khi vẽ lại): đa số nét đo được của hình (≥ 3/4, Core <see cref="DeployViewShifts.Uniform"/>) lệch CÙNG một vectơ so với điểm mốc lúc vẽ (<see cref="DeployTag.Ref"/>). Nét trên layer
        /// khóa / tắt / đóng băng (MOVE không dời được) và nét chưa có điểm mốc (bộ trước 24/11) không tính. Xoay / phóng / lật / sửa nhiều nét → lệch khác nhau → không phải dời
        /// nguyên. Chỉ đọc.
        /// </summary>
        private List<DeployViewMove> ViewMoves(RoomDeploy deploy, RoomDeployDrawing drawing)
        {
            var keys = new HashSet<string>(drawing.Views.Select(v => v.Key), StringComparer.Ordinal);
            var deltas = new Dictionary<string, List<Vector2>>(StringComparer.Ordinal);
            foreach (long handle in deploy.Handles)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity)
                    || !IsLoose(entity) || !(DeployRepresentation.Read(entity) is DeployTag tag) || tag.DeployId != deploy.Id || !keys.Contains(tag.View)
                    || !(tag.Ref is Vector2 at) || !Movable(entity) || !(RefPoint(entity) is Vector2 now) || tag.Note.Length > 0)
                {
                    continue; // ghi chú vật liệu: chữ dời tự do + đầu chấm đi theo cấu kiện → không dùng để nhận ra dời nguyên hình
                }

                if (!deltas.TryGetValue(tag.View, out List<Vector2>? list))
                {
                    deltas[tag.View] = list = new List<Vector2>();
                }

                list.Add(now - at);
            }

            return deltas.Select(d => DeployViewShifts.Uniform(d.Value) is Vector2 moved
                ? new DeployViewMove(d.Key, true, moved)
                : new DeployViewMove(d.Key, false, Vector2.Zero)).ToList();
        }

        /// <summary>
        /// Ký hiệu hướng nhìn của trích đoạn đang được giữ (người dùng dời tay) → chữ 4 ô ghi lại theo tên mặt cắt hiện tại (<see cref="DeployMarkup.DrawingSlots"/>), giữ chỗ — nếu
        /// không, chữ cũ trên nó lần sau bị đọc ngược thành "đổi tên" và hoàn lại tên người dùng vừa đổi ở chỗ khác. Vân tay giữ nguyên (vẫn là ký hiệu đã dời tay).
        /// </summary>
        private void RefreshKeptDrawingElev(RoomDeploy deploy, Dictionary<string, long> kept)
        {
            string[] texts = DeployMarkupRules.SlotTexts(DeployMarkupRules.SlotsByName(deploy.Markup.DrawingSlots, deploy.Elevations));
            foreach (long handle in kept.Values)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is BlockReference reference)
                    || !(DeployRepresentation.Read(reference) is DeployTag tag) || tag.SourceKind != DeployMarkupRules.SourceKind || tag.SourceId != DeployMarkupRules.ElevId
                    || tag.View == DeployMarkupRules.ViewKey)
                {
                    continue;
                }

                DeploySymbolItem? item = DrawingElevItemOrShared(deploy.Markup);
                IReadOnlyList<string> tags = item?.Tags ?? DeployMarkupRules.SlotTags;
                foreach (ObjectId attributeId in reference.AttributeCollection)
                {
                    if (!attributeId.IsErased && _tr.GetObject(attributeId, OpenMode.ForRead, false, true) is AttributeReference attribute)
                    {
                        int slot = tags.ToList().FindIndex(t => string.Equals(t, attribute.Tag, StringComparison.OrdinalIgnoreCase));
                        if (slot >= 0 && slot < texts.Length && attribute.TextString != texts[slot])
                        {
                            attribute.UpgradeOpen();
                            attribute.TextString = texts[slot];
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Tag phòng của bộ đang được giữ (người dùng dời tay) → ẩn / hiện tên + diện tích theo phòng (nút mắt mini panel phòng — Đồng bộ mọi hình, spec câu 23), giữ chỗ + vân tay.
        /// </summary>
        /// Tag / cos mặt bằng đã dời tay cũng theo nút mắt riêng hình (R3): ẩn = Visible false (giữ chỗ đã dời — bật lại hiện đúng chỗ đó).
        private void RefreshKeptRoomTags(Room room, RoomDeploy deploy, Dictionary<string, long> kept)
        {
            IReadOnlyCollection<string> hidden = RoomAttributeTags.HiddenLines(room);
            foreach (long handle in kept.Values)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity)
                    || !(DeployRepresentation.Read(entity) is DeployTag tag))
                {
                    continue;
                }

                bool? visible = null;
                BlockReference? reference = entity as BlockReference;
                if (tag.Key.Contains("/N/"))
                {
                    visible = !deploy.PartHidden(tag.View, RoomDeployRules.NotePart); // ghi chú vật liệu đã dời tay — nút mắt Ghi chú (26/11)
                }
                else if (reference is null)
                {
                    continue;
                }
                else if (tag.SourceKind == "room" && tag.SourceId == room.Id)
                {
                    ToolBlocks.SetHidden(_tr, reference, RoomAttributeTags.Visible.Select(v => v.Tag), hidden);
                    visible = !deploy.PartHidden(tag.View, RoomDeployRules.TagPart);
                }
                else if (tag.SourceKind == DeploySymbolKinds.Level)
                {
                    // Cos mặt bằng (dưới tag) và cos mặt cắt (26/11 — nút mắt Cos trên panel viền mặt cắt).
                    visible = !deploy.PartHidden(tag.View, RoomDeployRules.LevelPart) && !(tag.SourceId == LevelMarkRules.Plan && room.TagHideLevel)
                        && (tag.SourceId == LevelMarkRules.Plan || deploy.ShowLevels); // cos mặt cắt theo cả "Hiện cos" của bộ (như Core)
                }

                if (visible is bool show && entity.Visible != show)
                {
                    ((Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true)).Visible = show;
                }
            }
        }

        /// <summary>
        /// Mini panel cos (25/11): ký hiệu đang sửa chỉ bị sửa CHỮ (chưa dời / xoay / đổi layer / kéo riêng thuộc tính; chữ đã được lệnh đọc ngược vào thiết lập) → coi lại là của
        /// tool (đóng lại vân tay) để lần vẽ ngay sau theo panel; còn lại → giữ (mục 29). Trả true = sẽ vẽ lại.
        /// </summary>
        internal bool ReleaseLevelMark(ObjectId id)
        {
            if (id.IsNull || id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is BlockReference mark) || !(DeployRepresentation.Read(mark) is DeployTag tag)
                || MovedFromRef(mark, tag) || Math.Abs(mark.Rotation) > 1e-9 || mark.LayerId != DeployLayer(DeployLayers.Symbol)
                || Math.Abs(mark.ScaleFactors.X - mark.ScaleFactors.Y) > 1e-9 || ToolBlocks.MovedAttributes(_tr, mark).Count > 0)
            {
                return false;
            }

            string fingerprint = DeployRepresentation.Fingerprint(mark);
            if (fingerprint != tag.Fingerprint)
            {
                DeployRepresentation.Write((Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true), tag.WithFingerprint(fingerprint).WithSig(string.Empty)); // bỏ chữ ký: lần sau vẽ mới
            }

            return true;
        }

        /// <summary>Nét đã bị dời so với điểm mốc lúc vẽ (≥ 0,5); thẻ không có điểm mốc → coi như dời (giữ).</summary>
        private static bool MovedFromRef(Entity entity, DeployTag tag) =>
            !(tag.Ref is Vector2 at && RefPoint(entity) is Vector2 now) || (now - at).Length >= 0.5;

        /// <summary>Tên mặt cắt ở 4 ô ký hiệu hướng nhìn của trích đoạn (cùng cách xếp ô với <c>RoomDeployLayout.Plan</c>) — đọc chữ sửa đúng mặt cắt lần sau.</summary>
        private static void RememberDrawingSlots(RoomDeploy deploy, RoomDeployDrawing drawing, RoomDeploySource source) =>
            deploy.Markup.DrawingSlots = DeployMarkupRules.Slots(drawing.Elevations, 0, DeployMarkupRules.AxisOf(source.Input.Room.Points))
                .Select(e => e?.Name ?? string.Empty).ToList();

        /// <summary>Điểm mốc của nét: bản chèn block = điểm chèn (sửa chữ thuộc tính không làm lệch); nét khác = góc trái dưới khung bao (null = không có khung bao).</summary>
        internal static Vector2? RefPoint(Entity entity)
        {
            if (entity is BlockReference reference)
            {
                return new Vector2(reference.Position.X, reference.Position.Y);
            }

            try
            {
                return entity.Bounds is Extents3d box ? new Vector2(box.MinPoint.X, box.MinPoint.Y) : (Vector2?)null;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }
        }

        /// <summary>Nét nằm trên layer người dùng dời được (không khóa / tắt / đóng băng).</summary>
        private bool Movable(Entity entity) =>
            entity.Visible // nét đã ẩn bằng nút mắt (26/11) không chọn được bằng MOVE → không tính khi dò dời nguyên hình
            && _tr.GetObject(entity.LayerId, OpenMode.ForRead) is LayerTableRecord layer && !layer.IsLocked && !layer.IsOff && !layer.IsFrozen;

        /// <summary>
        /// Đối tượng nằm thẳng trong Model / Layout (không phải nét trong định nghĩa block). Block chủ đã xóa (Ctrl+V: AutoCAD dán vào block tạm, tách ra rồi xóa block tạm —
        /// nét trong block tạm vẫn "sống" — 09/12) → không phải.
        /// </summary>
        private bool IsLoose(Entity entity) => DeployOwners.InLayout(_tr, entity);

        /// <summary>Vẽ mọi hình thành đối tượng rời ở <paramref name="ownerId"/>, gắn thẻ nguồn; bỏ qua khóa đang giữ (sửa tay). Trả handle mới.</summary>
        private List<long> DrawLoose(RoomDeployDrawing drawing, RoomDeploy deploy, Vector2 origin, ObjectId ownerId, Dictionary<string, long> kept, RoomDeploySource source)
        {
            var handles = new List<long>();
            SymbolTables.EnsureRegApp(_tr, _db, DeployTag.App);
            var space = (BlockTableRecord)_tr.GetObject(ownerId, OpenMode.ForWrite);
            double? saved = _textHeightOverride;
            try
            {
                foreach (RoomViewDrawing view in drawing.Views.Where(v => deploy.Draws(v.Key))) // cụm chép: chỉ hình người dùng đã chép
                {
                    double scale = view.Scale > 0 ? view.Scale : drawing.Scale; // mỗi hình một khung: tỷ lệ riêng (TK13)
                    _textHeightOverride = _settings.PaperTextHeightMm * scale;
                    Vector2 at = deploy.ViewOrigin(view.Key, ReferenceEquals(view, drawing.Views[0]), origin, view.Offset); // bố cục người dùng sắp (24/11)
                    DeployViewShift entry = deploy.ShiftEntry(view.Key);

                    // Hình người dùng dời nguyên (13/12): gốc mới = gốc lần vẽ trước + độ dời → nét đã dời theo khớp chữ ký tính tại gốc CŨ → giữ nguyên tại chỗ.
                    string? movedStamp = _movedViews != null && _movedViews.TryGetValue(view.Key, out Vector2 viewMove) && entry.Drawn
                        && (new Vector2(entry.DrawnX, entry.DrawnY) + viewMove - at).Length < 0.01
                        ? ViewStamp(view, scale, new Vector2(entry.DrawnX, entry.DrawnY))
                        : null;
                    entry.Drawn = true;
                    entry.DrawnX = at.X;
                    entry.DrawnY = at.Y;
                    entry.ModelX = view.ModelOrigin.X;
                    entry.ModelY = view.ModelOrigin.Y;
                    entry.Magnify = view.Magnify > 0 ? view.Magnify : 1;
                    if (!ReferenceEquals(view, drawing.Views[0]))
                    {
                        // Tool chỉ tự xếp lúc hình xuất hiện lần đầu; sau đó hình ở yên chỗ đó (AGENTS.md mục 29) — đổi tỷ lệ / cỡ hình khác không kéo nó đi.
                        entry.Pinned = true;
                        entry.X = at.X;
                        entry.Y = at.Y;
                    }
                    DrawView(space, view, deploy, scale, at, kept, handles, source, movedStamp);
                }
            }
            finally
            {
                _textHeightOverride = saved;
                _capture = null;
            }

            return handles;
        }

        /// <param name="movedStamp">Hình người dùng vừa dời nguyên: phần chung chữ ký tại gốc hình lần vẽ trước — nét chỉ dời theo hình (<see cref="Pool"/> có độ dời) khớp thì giữ.</param>
        private void DrawView(BlockTableRecord space, RoomViewDrawing view, RoomDeploy deploy, double scale, Vector2 o, Dictionary<string, long> kept, List<long> handles,
            RoomDeploySource source, string? movedStamp = null)
        {
            string key = view.Key;
            string stamp = ViewStamp(view, scale, o);
            _drawnViews.Add(key);
            var ordered = new List<ObjectId>(); // mọi đối tượng của hình theo thứ tự chồng
            int reusedHere = 0;
            var keys = new DeployItemKeys(); // mã cố định theo nội dung (16/12)
            var keptItems = new HashSet<string>(kept.Keys.Select(DeployItemKeys.ItemKey), StringComparer.Ordinal); // món nhiều đối tượng: sửa một cái = giữ cả món
            int madeHere = 0;
            void Put(string itemKey, DeploySource src, string role, object? input, Func<Entity?> make, string note = "")
            {
                if (SkipRemoved(itemKey) || keptItems.Contains(itemKey))
                {
                    return;
                }

                // input = null: không dùng lại được (bản chép nội dung block tầng / nền — nội dung đổi mà đầu vào không đổi).
                string signature = input is null ? string.Empty : DeployItemSignature.Of(stamp, role, input);
                if (signature.Length > 0 && (Take(signature, itemKey)
                    ?? (movedStamp is null ? null : Take(ShiftedPrefix + DeployItemSignature.Of(movedStamp, role, input), itemKey))) is List<Reusable> same)
                {
                    for (int i = 0; i < same.Count; i++)
                    {
                        var again = new DeployTag
                        {
                            DeployId = deploy.Id,
                            View = key,
                            Role = role,
                            SourceKind = src.Kind,
                            SourceId = src.Id,
                            Key = same.Count == 1 ? itemKey : itemKey + "." + i.ToString(CultureInfo.InvariantCulture),
                        };
                        ordered.Add(Retag(same[i], again.WithNote(note), signature));
                        handles.Add(same[i].Handle);
                        _itemBook[same[i].Handle] = itemKey;
                        reusedHere++;
                    }

                    return;
                }

                _capture = new List<Entity>();
                Entity? made;
                try
                {
                    made = make();
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    made = null;
                }

                List<Entity> entities = _capture;
                _capture = null;
                if (made != null && !entities.Contains(made))
                {
                    entities.Add(made);
                }

                for (int i = 0; i < entities.Count; i++)
                {
                    Entity entity = entities[i];
                    var tag = new DeployTag
                    {
                        DeployId = deploy.Id,
                        View = key,
                        Role = role,
                        SourceKind = src.Kind,
                        SourceId = src.Id,
                        Key = entities.Count == 1 ? itemKey : itemKey + "." + i.ToString(CultureInfo.InvariantCulture),
                    };
                    string sig = signature.Length == 0 ? string.Empty
                        : signature + "/" + i.ToString(CultureInfo.InvariantCulture) + "/" + entities.Count.ToString(CultureInfo.InvariantCulture);
                    DeployRepresentation.Write(entity, tag.WithFingerprint(DeployRepresentation.Fingerprint(entity)).WithRef(RefPoint(entity)).WithNote(note).WithSig(sig)); // điểm mốc: nhận ra dời nguyên hình (24/11); ghi chú: chỗ chấm + chữ tool đặt (25/11)
                    _itemBook[entity.Handle.Value] = itemKey;
                    handles.Add(entity.Handle.Value);
                    ordered.Add(entity.ObjectId);
                    madeHere++;
                }
            }

            // Block nhóm trước (nằm dưới dim / ký hiệu).
            foreach (string group in view.Groups)
            {
                string captured = group;
                object? input = GroupBlockGroups.XrefName(group) is string name && source.Xrefs.TryGetValue(name, out XrefModel? direct)
                    ? new { Block = direct.BlockId.Handle.Value, Transform = direct.Transform.ToArray(), view.Clip, view.ModelOrigin, source.ModelAngle } // xref đổi nội dung thì bản chèn tự đổi → giữ nguyên
                    : null;
                Put($"{key}/G/{group}", new DeploySource(GroupSourceKind, group), GroupSourceKind, input, () => GroupInsert(space, view, captured, o, source, scale));
            }

            // Hốc trên nền đối tác / block nhóm (spec walls/niche.md): vùng che miệng hốc nằm trên bản chèn nền, dưới nét của hình.
            foreach (DeployMask mask in view.Masks.Where(m => m.Points.Count >= 3))
            {
                DeployMask captured = mask;
                Put(keys.Next(key, "W", captured), mask.Source, nameof(DeployStroke.Visible), captured, () => MaskEntity(space, captured, o));
            }

            // Mặt cắt phòng theo block nhóm (B5): nét cắt / nhìn + hatch nằm trong block, ở đây chỉ chú thích.
            bool sectionBlock = UsesSectionBlock(view, source);
            if (sectionBlock)
            {
                // Định nghĩa cập nhật MỖI lần (kể cả khi bản chèn bị dời tay → Put giữ, không chèn lại).
                (ObjectId sectionId, Vector2 sectionOrigin) = PrepareSectionBlock(view, deploy, source, scale);
                Put($"{key}/G/section", new DeploySource(GroupSourceKind, "section"), GroupSourceKind, new { Block = sectionId.Handle.Value, sectionOrigin },
                    () => SectionInsert(space, sectionId, sectionOrigin, o));
            }

            foreach (DeployLine line in view.Lines.Where(l => !l.PreviewOnly && !(sectionBlock && SectionBlockRules.InBlock(l))))
            {
                DeployLine captured = line;
                Put(keys.Next(key, "L", captured), line.Source, line.Kind.ToString(), captured, () => Stroke(space, EntityFactory.CreateLine(Shift(captured.Line, o)), captured.Kind, scale, captured.LayerRole));
            }

            foreach (DeployLeader leader in view.Leaders.Where(l => l.Points.Count >= 2))
            {
                DeployLeader captured = leader;
                Put(keys.Next(key, "LD", captured), leader.Source, DeployLayers.Symbol, captured, () => LeaderEntity(space, captured, o, scale));
            }

            foreach (DeployHatch hatch in view.Hatches.Where(h => !h.PreviewOnly && !(sectionBlock && SectionBlockRules.InBlock(h))))
            {
                DeployHatch captured = hatch;
                Put(keys.Next(key, "H", captured), hatch.Source, DeployLayers.Hatch, captured, () => Fill(space, captured, o, scale));
            }

            foreach (DeployPolyline polyline in view.Polylines.Where(p => !(sectionBlock && SectionBlockRules.InBlock(p))))
            {
                DeployPolyline captured = polyline;
                string itemKey = polyline.Source.Kind == RoomDeployRules.BorderSourceKind ? $"{key}/B" : keys.Next(key, "P", captured); // viền: khóa cố định (không theo thứ tự)
                Put(itemKey, polyline.Source, polyline.Kind.ToString(), captured, () => Styled(Stroke(space, Poly(captured, o), captured.Kind, scale, captured.LayerRole), captured));
            }

            if (!sectionBlock)
            {
                foreach (DeployDoorBlock door in view.DoorBlocks)
                {
                    DeployDoorBlock captured = door; // cửa theo mẫu (spec door-views.md): block <Mã>_CUA_<mã>_MD / _MC
                    Put(keys.Next(key, "DB", captured), door.Source, DeployLayers.Door, new { captured, scale }, () => DoorInsert(space, captured, o, scale));
                }
            }

            if (view.Frame != null)
            {
                DeployPolyline frame = view.Frame;
                Put($"{key}/F", DeploySource.None, nameof(DeployStroke.Frame), new { frame, deploy.Frame }, () => FrameEntity(space, frame, o, deploy.Frame, scale));
            }

            foreach ((Vector2 center, double radius) in view.Circles)
            {
                Vector2 c = center;
                double r = radius;
                Put(keys.Next(key, "C", c, r), DeploySource.None, DeployLayers.Text, new { c, r }, () => Append(space, new Circle((c + o).ToPoint3d(), Vector3d.ZAxis, r), DeployLayer(DeployLayers.Text)));
            }

            foreach (DeployText label in view.Texts)
            {
                DeployText captured = label;
                Put(keys.Next(key, "T", captured), label.Source, DeployLayers.Text, captured, () => Text(space, captured.Text, captured.At + o, captured.Height, captured.Rotation, captured.LeftAligned));
            }

            // Ghi chú vật liệu = Leader + chữ như ký hiệu trích đoạn (25/11): chữ người dùng đã dời / sửa → giữ chỗ, leader nối lại tới chữ; leader đã sửa → chấm đi theo cấu kiện
            // (trừ khi người dùng kéo chấm), đầu ngoài nối tới chữ. Chưa sửa → vẽ lại từ dữ liệu.
            foreach (DeployNote note in view.Notes)
            {
                DeployNote captured = note;
                string baseKey = $"{key}/N/{note.Id}";
                Vector2 end = note.TextAt + o;
                if (kept.TryGetValue(baseKey + "/T", out long textHandle))
                {
                    end = FollowNoteText(textHandle, captured, view, o) ?? end;
                }
                else
                {
                    Vector2 placedEnd = end;
                    Put(baseKey + "/T", note.Source, DeployLayers.Text, new { captured, placedEnd }, () => NoteText(space, captured, placedEnd, scale), DeployNoteRules.Memory(placedEnd, note.Text));
                }

                Vector2 shoulder = end;
                Vector2? elbow = note.Elbow.HasValue ? new Vector2(note.Anchor.X + o.X, shoulder.Y) : (Vector2?)null;
                if (kept.TryGetValue(baseKey + "/L", out long leaderHandle))
                {
                    FollowNoteLeader(leaderHandle, captured, o, shoulder);
                }
                else
                {
                    Put(baseKey + "/L", note.Source, DeployLayers.Symbol, new { captured, shoulder, elbow }, () => NoteLeader(space, captured, o, shoulder, elbow, scale),
                        DeployNoteRules.Memory(note.Anchor + o, note.Text));
                }
            }

            if (view.Dims.Count > 0)
            {
                ObjectId style = EnsureDimStyle(scale); // kiểu dim mẫu chung (11/11), không còn kiểu riêng TPA_TK_DIM_
                List<string> dimKeys = view.Dims.Select(d => keys.Next(key, "D", d)).ToList();
                for (int di = 0; di < view.Dims.Count; di++)
                {
                    DimLine captured = view.Dims[di];
                    string dimKey = dimKeys[di];
                    if (UserDimsCover(captured.A + o, captured.B + o, kept))
                    {
                        SkipRemoved(dimKey); // người dùng đã tự dim chỗ này (tách / gộp tay) → không vẽ đè (16/12)
                        continue;
                    }

                    Put(dimKey, DeploySource.None, DeployLayers.Dim, new { captured, Style = style.Handle.Value }, () =>
                    {
                        Vector2 a = captured.A + o;
                        Vector2 b = captured.B + o;
                        // Gốc gióng ở chân (về phía hình — quy chuẩn dim tự động, 24/11); đường dim vẫn ở hàng của nó.
                        var dimension = new RotatedDimension((b - a).Angle, (a + captured.Foot).ToPoint3d(), (b + captured.Foot).ToPoint3d(), ((a + b) / 2).ToPoint3d(), string.Empty, style);
                        Append(space, dimension, DeployLayer(DeployLayers.Dim));
                        dimension.DimensionStyle = style; // SetDatabaseDefaults đặt về kiểu hiện hành
                        dimension.Dimtix = true;
                        if (Math.Abs(view.Magnify - 1) > 1e-9)
                        {
                            dimension.Dimlfac = 1 / view.Magnify; // hình phóng (R3b — tỷ lệ hình khác tỷ lệ khung): số dim vẫn là kích thước thật
                        }

                        dimension.RecomputeDimensionBlock(true);
                        return dimension;
                    });
                }
            }

            foreach (DeploySymbol symbol in view.Symbols)
            {
                DeploySymbol captured = symbol;
                string symbolKey = symbol.Kind == DeploySymbolKinds.Elevation ? $"{key}/S/elev" // khóa cố định (giữ tay không trùng ký hiệu khác)
                    : !symbol.Source.IsEmpty ? keys.Next(key, "S", symbol.Kind, symbol.Source) : keys.Next(key, "S", captured); // ký hiệu có nguồn: theo nguồn (dời tay giữ khi chữ đổi)
                Put(symbolKey, symbol.Source, DeployLayers.Text, captured, () => InsertSymbol(space, captured, o));
            }

            foreach (DeployBlock block in view.Blocks)
            {
                DeployBlock captured = block;
                if (!source.FurnitureBlocks.TryGetValue(block.Source.Id, out ObjectId blockId) || blockId.IsErased)
                {
                    continue;
                }

                Put(keys.Next(key, "B", captured), block.Source, nameof(DeployStroke.Furniture), new { captured, Block = blockId.Handle.Value }, () =>
                {
                    var reference = new BlockReference((captured.Position + o).ToPoint3d(), blockId)
                    {
                        Rotation = captured.Rotation,
                        ScaleFactors = new Scale3d(captured.ScaleX, captured.ScaleY, 1),
                    };
                    return Append(space, reference, DeployLayer(nameof(DeployStroke.Furniture)));
                });
            }

            // Tên hình (trừ mặt bằng chính — tên mặt bằng nằm trong neo).
            if (view.TitleBlock is DeployTitle title && view.Kind != RoomViewDrawing.PlanKind)
            {
                Put($"{key}/TT", DeploySource.None, DeployLayers.Text, new { title.Text, title.Center, title.Height }, () => Text(space, title.Text, title.Center + o, title.Height, 0));
                if (title.ScaleText.Length > 0)
                {
                    Put($"{key}/TS", DeploySource.None, DeployLayers.Text, new { title.ScaleText, title.ScaleCenter, title.ScaleHeight }, () => Text(space, title.ScaleText, title.ScaleCenter + o, title.ScaleHeight, 0));
                }
            }

            if (reusedHere > 0 && madeHere > 0)
            {
                RestoreDrawOrder(space, ordered);
            }
        }

        /// <summary>
        /// Ký hiệu = BLOCK CÓ THUỘC TÍNH (TK13, ADR-0010 / 0011): định nghĩa theo tên băm hình học (tạo một lần), chèn tại chỗ + điền thuộc tính — đối tác không có TP-Arch
        /// sửa chữ được (EATTEDIT); sửa rồi ⟳ thì giữ (vân tay gồm chữ thuộc tính).
        /// </summary>
        private Entity InsertSymbol(BlockTableRecord space, DeploySymbol symbol, Vector2 o)
        {
            // Ký hiệu lên layer ký hiệu của bảng ⚙ Tiêu chuẩn (24/11 — "Layer chưa đúng theo thiết lập"): tag phòng → layer phòng; cos, mã cửa, hướng nhìn, bóng… → layer ký hiệu.
            ObjectId layer = DeployLayer(symbol.Kind == DeploySymbolKinds.RoomTag ? DeployLayers.Room : DeployLayers.Symbol);
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            BlockReference reference;
            if (symbol.Kind == DeploySymbolKinds.GridBubble)
            {
                // Bóng trục (ADR-0020): cùng block bóng với lưới trên mặt bằng, Scale = tỷ lệ của hình.
                reference = new BlockReference((symbol.At + o).ToPoint3d(), GridBubbleBlocks.Ensure(_tr, _db, _settings))
                {
                    Rotation = symbol.Rotation,
                    ScaleFactors = new Scale3d(symbol.Scale > 0 ? symbol.Scale : 1),
                };
            }
            else if (symbol.CustomBlock.Length > 0 && !TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(_tr, _db, symbol.CustomBlock).IsNull)
            {
                // Block người dùng tự vẽ (V4): tâm hình rơi vào chỗ đặt, co giãn theo tỷ lệ bản vẽ, xoay theo phòng.
                double k = symbol.CustomScale > 0 ? symbol.CustomScale : 1;
                double c = Math.Cos(symbol.Rotation);
                double s = Math.Sin(symbol.Rotation);
                Vector2 center = symbol.CustomCenter * k;
                Vector2 at = symbol.At + o - new Vector2((center.X * c) - (center.Y * s), (center.X * s) + (center.Y * c));
                reference = new BlockReference(at.ToPoint3d(), TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(_tr, _db, symbol.CustomBlock)) { Rotation = symbol.Rotation, ScaleFactors = new Scale3d(k) };
            }
            else
            {
                double s = symbol.Scale > 0 ? symbol.Scale : 1;
                reference = new BlockReference((symbol.At + o).ToPoint3d(), EnsureSymbolBlock(symbol, layer))
                {
                    Rotation = symbol.Rotation,
                    ScaleFactors = new Scale3d(s)
                };
            }

            Append(space, reference, layer);
            var values = symbol.Attributes.ToDictionary(a => a.Tag, a => a.Value, StringComparer.OrdinalIgnoreCase);
            ToolBlocks.SetAttributes(_tr, reference, values);
            if (symbol.Attributes.Any(a => a.Invisible))
            {
                ToolBlocks.SetHidden(_tr, reference, symbol.Attributes.Select(a => a.Tag), symbol.Attributes.Where(a => a.Invisible).Select(a => a.Tag)); // tag phòng ẩn tên / diện tích
            }

            return reference;
        }

        private ObjectId EnsureSymbolBlock(DeploySymbol symbol, ObjectId layer)
        {
            // Nét TRONG định nghĩa block không phải nét rời của bộ: tắt gom (_capture) khi dựng block. Lỗi 08/11 (ảnh: ký hiệu chỉ còn chữ) — nét trong block bị gắn thẻ
            // TPA_REPR + lưu handle → ⟳ sau xóa mất vòng tròn / mũi tên khỏi định nghĩa block.
            List<Entity>? capture = _capture;
            _capture = null;
            try
            {
                return EnsureSymbolBlockCore(symbol);
            }
            finally
            {
                _capture = capture;
            }
        }

        /// <summary>Định nghĩa block ký hiệu — dùng chung với mặt bằng gốc (<see cref="TPArch.Cad.AutoCAD.Interop.SymbolBlocks"/>), thuộc tính trên layer chữ của bộ.</summary>
        private ObjectId EnsureSymbolBlockCore(DeploySymbol symbol) => TPArch.Cad.AutoCAD.Interop.SymbolBlocks.Ensure(_tr, _db, symbol, DeployLayer(DeployLayers.Text));

        /// <summary>
        /// Leader chấm tròn (ký hiệu trích đoạn → nét đứt, người dùng chốt 10/11 theo mẫu): đối tượng Leader chuẩn, layer ký hiệu, kiểu dim <c>TPA_TK_LEADER_&lt;tỷ lệ&gt;</c>
        /// (đầu Dot cỡ <see cref="DeployLeader.ArrowPaper"/> mm giấy × tỷ lệ) — đối tác kéo grip / đổi đầu mũi tên bằng Properties như leader vẽ tay.
        /// </summary>
        private Entity LeaderEntity(BlockTableRecord space, DeployLeader leader, Vector2 o, double scale)
        {
            var entity = new Leader();
            foreach (Vector2 p in leader.Points)
            {
                entity.AppendVertex((p + o).ToPoint3d());
            }

            Append(space, entity, DeployLayer(DeployLayers.Symbol));
            entity.DimensionStyle = EnsureLeaderStyle(scale, leader.ArrowPaper); // SetDatabaseDefaults đặt về kiểu hiện hành
            entity.HasArrowHead = true;
            try
            {
                entity.EvaluateLeader();
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Leader vẫn đúng điểm; AutoCAD tự tính lại lúc vẽ.
            }

            return entity;
        }

        /// <summary>Khe chân chữ ↔ vai (mm giấy).</summary>
        private const double NoteGapPaper = 0.8;

        /// <summary>
        /// Ghi chú vật liệu mặt cắt — CÙNG cách ký hiệu trích đoạn (người dùng 25/11 chốt "Leader + chữ như trích đoạn", hình mẫu): Leader đầu chấm trên layer ký hiệu (kiểu dim
        /// <c>TPA_TK_LEADER_&lt;tỷ lệ&gt;</c>), chấm trên cấu kiện → (gãy vuông góc) → vai ngang tới đầu ngoài <paramref name="end"/>. Đỉnh thật của Leader → grip từng đỉnh.
        /// </summary>
        private Entity NoteLeader(BlockTableRecord space, DeployNote note, Vector2 o, Vector2 end, Vector2? elbow, double scale)
        {
            var entity = new Leader();
            entity.AppendVertex((note.Anchor + o).ToPoint3d());
            if (elbow is Vector2 bend && (bend - end).Length > TPArch.Core.Geometry.Tolerance.Length && (bend - (note.Anchor + o)).Length > TPArch.Core.Geometry.Tolerance.Length)
            {
                entity.AppendVertex(bend.ToPoint3d());
            }

            entity.AppendVertex(end.ToPoint3d());
            Append(space, entity, DeployLayer(DeployLayers.Symbol));
            entity.DimensionStyle = EnsureLeaderStyle(scale, DeployMarkupRules.LeaderDotPaper); // SetDatabaseDefaults đặt về kiểu hiện hành
            SetNoteArrow(entity, note.Arrow);
            try
            {
                entity.EvaluateLeader();
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Leader vẫn đúng điểm; AutoCAD tự tính lại lúc vẽ.
            }

            return entity;
        }

        /// <summary>Chữ ghi chú (layer chữ) NẰM TRÊN vai, sát đầu ngoài, chạy vào phía hình: cột trái canh trái, cột phải canh phải; chân chữ cách vai một khe.</summary>
        private Entity NoteText(BlockTableRecord space, DeployNote note, Vector2 end, double scale)
        {
            var text = new DBText { TextString = note.Text, Height = note.Height };
            Append(space, text, DeployLayer(DeployLayers.Text));
            Point3d at = (end + new Vector2(0, NoteGapPaper * scale)).ToPoint3d();
            if (note.Left)
            {
                text.Position = at; // canh trái + chân dòng: điểm đặt = Position
            }
            else
            {
                text.HorizontalMode = TextHorizontalMode.TextRight;
                text.VerticalMode = TextVerticalMode.TextBase;
                text.AlignmentPoint = at;
                text.AdjustAlignment(_db);
            }

            return text;
        }

        /// <summary>Đầu ngoài vai suy từ chữ ghi chú đang có (chữ canh trái: điểm đặt; canh phải: điểm canh) trừ khe.</summary>
        private Vector2 NoteEnd(DBText text)
        {
            Point3d at = text.HorizontalMode == TextHorizontalMode.TextLeft ? text.Position : text.AlignmentPoint;
            double gap = NoteGapPaper * text.Height / (_settings.PaperTextHeightMm > 0 ? _settings.PaperTextHeightMm : 2.5);
            return new Vector2(at.X, at.Y - gap);
        }

        /// <summary>
        /// Chữ ghi chú người dùng đã dời / sửa (giữ chỗ): chữ theo dữ liệu mới TRỪ KHI người dùng đã sửa chữ (so với chữ tool đặt lần trước). Trả đầu ngoài vai theo chỗ chữ đang
        /// nằm (leader nối lại tới đó). null = không đọc được.
        /// </summary>
        private Vector2? FollowNoteText(long handle, DeployNote note, RoomViewDrawing view, Vector2 o)
        {
            try
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is DBText text)
                    || !(DeployRepresentation.Read(text) is DeployTag tag))
                {
                    return null;
                }

                // Kéo chữ sang phía BÊN KIA chấm (25/11 — "dời chữ ghi chú qua bên cạnh thì tool tự động gióng text chuẩn lại"): đổi canh theo phía mới, đầu ngoài gióng theo cột
                // phía đó (không đè hàng dim / cos), cao độ chữ giữ chỗ người dùng kéo. Cùng phía → giữ nguyên chỗ (tự do).
                if (!double.IsNaN(view.NoteLeftColumn) && SideSwitched(text, note.Anchor.X + o.X) is bool toLeft)
                {
                    double width = ViewRules.EstimateWidth(text.TextString, text.Height);
                    double outer = o.X + (toLeft ? Math.Min(view.NoteLeftOuter, view.NoteLeftColumn - width) : Math.Max(view.NoteRightOuter, view.NoteRightColumn + width));
                    double baseY = (text.HorizontalMode == TextHorizontalMode.TextLeft ? text.Position : text.AlignmentPoint).Y;
                    text = (DBText)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                    text.VerticalMode = TextVerticalMode.TextBase;
                    if (toLeft)
                    {
                        text.HorizontalMode = TextHorizontalMode.TextLeft;
                        text.Position = new Point3d(outer, baseY, 0);
                    }
                    else
                    {
                        text.HorizontalMode = TextHorizontalMode.TextRight;
                        text.AlignmentPoint = new Point3d(outer, baseY, 0);
                        text.AdjustAlignment(_db);
                    }
                }

                Vector2 end = NoteEnd(text);
                string placed = DeployNoteRules.TryRead(tag.Note, out Vector2 _, out string toolText) ? toolText : text.TextString;
                if (string.Equals(text.TextString.Trim(), placed.Trim(), StringComparison.Ordinal) && !string.Equals(text.TextString, note.Text, StringComparison.Ordinal))
                {
                    text = (DBText)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                    text.TextString = note.Text; // người dùng chưa sửa chữ → theo ô hoàn thiện / chữ riêng mới (chỗ chữ giữ)
                    if (text.HorizontalMode != TextHorizontalMode.TextLeft)
                    {
                        text.AdjustAlignment(_db);
                    }
                }

                string memory = DeployNoteRules.Memory(end, note.Text);
                if (!string.Equals(memory, tag.Note, StringComparison.Ordinal))
                {
                    if (!text.IsWriteEnabled)
                    {
                        text = (DBText)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                    }

                    DeployRepresentation.Write(text, tag.WithNote(memory)); // vân tay cũ giữ → lần sau vẫn là chữ đã dời
                }

                return end;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Chữ ghi chú " + note.Id + " không đọc được.", ex);
                return null;
            }
        }

        /// <summary>Chữ ghi chú nằm phía nào so với chấm: true = vừa sang trái (đang canh phải), false = vừa sang phải (đang canh trái), null = vẫn đúng phía.</summary>
        private static bool? SideSwitched(DBText text, double anchorX)
        {
            Extents3d box;
            try
            {
                box = text.GeometricExtents;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }

            bool justifiedLeft = text.HorizontalMode == TextHorizontalMode.TextLeft;
            bool nowLeft = (box.MinPoint.X + box.MaxPoint.X) / 2 < anchorX;
            return nowLeft == justifiedLeft ? (bool?)null : nowLeft;
        }

        /// <summary>
        /// Leader ghi chú người dùng đã sửa (kéo đỉnh): đầu chấm đi theo cấu kiện TRỪ KHI người dùng đã kéo chấm khỏi chỗ tool đặt; đầu ngoài nối lại tới chữ (<paramref name="end"/>);
        /// điểm gãy thẳng đứng trên chấm đi theo chấm + cao độ vai. Đỉnh giữa khác người dùng kéo → giữ.
        /// </summary>
        private void FollowNoteLeader(long handle, DeployNote note, Vector2 o, Vector2 end)
        {
            try
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is Leader leader)
                    || !(DeployRepresentation.Read(leader) is DeployTag tag) || leader.NumVertices < 2)
                {
                    return;
                }

                Vector2 anchor = note.Anchor + o;
                Point3d first = leader.VertexAt(0);
                Point3d last = leader.VertexAt(leader.NumVertices - 1);
                (Vector2 arrow, string _) = DeployNoteRules.Follow(new Vector2(first.X, first.Y), note.Text, tag.Note, anchor, note.Text, 1.0);
                bool moveArrow = (arrow - new Vector2(first.X, first.Y)).Length > 1e-6;
                bool moveEnd = (end - new Vector2(last.X, last.Y)).Length > 1e-6;
                string memory = DeployNoteRules.Memory(anchor, note.Text);
                if (!moveArrow && !moveEnd && string.Equals(memory, tag.Note, StringComparison.Ordinal))
                {
                    return;
                }

                leader = (Leader)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (leader.NumVertices >= 3)
                {
                    Point3d bend = leader.VertexAt(1);
                    if (Math.Abs(bend.X - first.X) < 1e-3)
                    {
                        leader.SetVertexAt(1, new Point3d(arrow.X, end.Y, bend.Z)); // gãy vuông góc giữ thẳng đứng trên chấm, ngang vai
                    }
                }

                if (moveArrow)
                {
                    leader.SetVertexAt(0, arrow.ToPoint3d());
                }

                if (moveEnd)
                {
                    leader.SetVertexAt(leader.NumVertices - 1, new Point3d(end.X, end.Y, last.Z));
                }

                try
                {
                    leader.EvaluateLeader();
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // AutoCAD tự tính lại lúc vẽ.
                }

                DeployRepresentation.Write(leader, tag.WithNote(memory)); // vân tay cũ giữ → lần sau vẫn là leader đã sửa
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Leader ghi chú " + note.Id + " không đi theo được.", ex); // một ghi chú lỗi không làm hỏng cả lần vẽ
            }
        }

        /// <summary>Chữ ghi chú đã sửa tay còn giữ mà hình không còn ghi chú đó (tắt mặt cắt, xóa ô hoàn thiện…): ghi lại chỗ nhớ = chỗ đang nằm → không gửi đồng bộ lặp.</summary>
        private void RefreshKeptNoteTexts(Dictionary<string, long> kept)
        {
            foreach (KeyValuePair<string, long> item in kept.Where(k => k.Key.Contains("/N/") && k.Key.EndsWith("/T", StringComparison.Ordinal)))
            {
                try
                {
                    if (!_db.TryGetObjectId(new Handle(item.Value), out ObjectId id) || id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is DBText text)
                        || !(DeployRepresentation.Read(text) is DeployTag tag))
                    {
                        continue;
                    }

                    Vector2 end = NoteEnd(text);
                    string placedText = DeployNoteRules.TryRead(tag.Note, out Vector2 placed, out string toolText) ? toolText : text.TextString;
                    if (tag.Note.Length == 0 || (end - placed).Length > 1)
                    {
                        DeployRepresentation.Write((DBText)_tr.GetObject(id, OpenMode.ForWrite, false, true), tag.WithNote(DeployNoteRules.Memory(end, placedText)));
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    ProjectRuntime.Logger?.Error("Chữ ghi chú " + item.Key + " không ghi lại được chỗ nhớ.", ex);
                }
            }
        }

        /// <summary>
        /// Chữ ghi chú đã dời khỏi đầu leader (kéo chữ bằng grip / MOVE) — bộ theo dõi gửi đồng bộ để leader nối lại ngay sau lệnh. Chỉ đọc.
        /// </summary>
        internal bool NotesDisconnected(RoomDeploy deploy)
        {
            // So với chỗ nhớ của CHÍNH chữ (đầu vai lúc tool đặt / nối lại lần trước) — mỗi lần đồng bộ ghi lại chỗ nhớ → một lần là xong, không lặp kể cả khi nối lại lỗi.
            foreach (long handle in deploy.Handles)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && _tr.GetObject(id, OpenMode.ForRead, false, true) is DBText text
                    && DeployRepresentation.Read(text) is DeployTag tag && tag.Key.Contains("/N/") && tag.Key.EndsWith("/T", StringComparison.Ordinal)
                    && DeployNoteRules.TryRead(tag.Note, out Vector2 placed, out string _) && (NoteEnd(text) - placed).Length > 1)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Chỉ chữ ghi chú bị dời (mô hình không đổi — <see cref="DeployDirt.NotesOnly"/>): nối lại đầu ngoài leader tới chữ NGAY TẠI CHỖ, ghi chỗ nhớ mới — không dựng lại cả bộ,
        /// không xóa / tạo lại nét nào (người dùng 13/12: dời chữ ghi chú, dời nguyên mặt cắt bị lag vì cả bộ vẽ lại). Leader đi cùng chữ (dời nguyên hình) → chỉ ghi chỗ nhớ.
        /// Cùng luật với <see cref="FollowNoteLeader"/> (chấm giữ chỗ, điểm gãy thẳng đứng trên chấm theo cao độ vai). false = phải vẽ lại cả bộ (chữ kéo sang phía bên kia chấm → gióng
        /// cột theo hình, ghi chú thiếu leader) — chưa sửa gì.
        /// </summary>
        internal bool ReconnectNotes(RoomDeploy deploy)
        {
            var texts = new List<(ObjectId Id, string Base, DeployTag Tag, Vector2 End, string ToolText)>();
            var leaders = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
            foreach (long handle in deploy.Handles)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity)
                    || !(DeployRepresentation.Read(entity) is DeployTag tag) || !tag.Key.Contains("/N/") || tag.Key.Length < 3)
                {
                    continue;
                }

                string baseKey = tag.Key.Substring(0, tag.Key.Length - 2);
                if (entity is Leader && tag.Key.EndsWith("/L", StringComparison.Ordinal))
                {
                    leaders[baseKey] = id;
                }
                else if (entity is DBText text && tag.Key.EndsWith("/T", StringComparison.Ordinal) && DeployNoteRules.TryRead(tag.Note, out Vector2 placed, out string toolText)
                    && (NoteEnd(text) - placed).Length > 1)
                {
                    texts.Add((id, baseKey, tag, NoteEnd(text), toolText));
                }
            }

            // Xét hết trước khi sửa: một ghi chú phải vẽ lại cả bộ → không sửa gì ở đây.
            var plan = new List<(ObjectId Text, DeployTag Tag, Vector2 End, string ToolText, ObjectId Leader)>();
            foreach ((ObjectId id, string baseKey, DeployTag tag, Vector2 end, string toolText) in texts)
            {
                if (!leaders.TryGetValue(baseKey, out ObjectId leaderId) || !(_tr.GetObject(leaderId, OpenMode.ForRead, false, true) is Leader leader) || leader.NumVertices < 2)
                {
                    return false;
                }

                if (SideSwitched((DBText)_tr.GetObject(id, OpenMode.ForRead, false, true), leader.VertexAt(0).X) != null)
                {
                    return false; // kéo chữ sang phía bên kia chấm: gióng theo cột ghi chú của hình (chỉ lần dựng hình mới biết cột)
                }

                plan.Add((id, tag, end, toolText, leaderId));
            }

            foreach ((ObjectId textId, DeployTag tag, Vector2 end, string toolText, ObjectId leaderId) in plan)
            {
                var leader = (Leader)_tr.GetObject(leaderId, OpenMode.ForRead, false, true);
                Point3d first = leader.VertexAt(0);
                Point3d last = leader.VertexAt(leader.NumVertices - 1);
                if ((end - new Vector2(last.X, last.Y)).Length > 1e-6)
                {
                    DeployTag? leaderTag = DeployRepresentation.Read(leader);
                    bool fresh = leaderTag != null && leaderTag.Fingerprint == DeployRepresentation.Fingerprint(leader);
                    leader.UpgradeOpen();
                    if (leader.NumVertices >= 3)
                    {
                        Point3d bend = leader.VertexAt(1);
                        if (Math.Abs(bend.X - first.X) < 1e-3)
                        {
                            leader.SetVertexAt(1, new Point3d(first.X, end.Y, bend.Z)); // gãy vuông góc giữ thẳng đứng trên chấm, ngang vai
                        }
                    }

                    leader.SetVertexAt(leader.NumVertices - 1, new Point3d(end.X, end.Y, last.Z));
                    try
                    {
                        leader.EvaluateLeader();
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // AutoCAD tự tính lại lúc vẽ.
                    }

                    if (fresh)
                    {
                        // Leader tool vẽ, chưa ai sửa: vẫn là của tool (lần vẽ lại sau dựng từ dữ liệu — như ApplyNoteEdit); bỏ chữ ký vì đầu vào (vai) đã khác.
                        DeployRepresentation.Write(leader, leaderTag!.WithFingerprint(DeployRepresentation.Fingerprint(leader)).WithSig(string.Empty));
                    }
                }

                DeployRepresentation.Write((DBText)_tr.GetObject(textId, OpenMode.ForWrite, false, true), tag.WithNote(DeployNoteRules.Memory(end, toolText))); // vân tay cũ giữ: vẫn là chữ đã dời
            }

            return true;
        }

        /// <summary>
        /// Mini panel ghi chú (25/11): áp thẳng lên ghi chú đang chọn — chữ (giữ chỗ chữ; chỗ nhớ của tool đổi theo), đầu leader, dáng (thẳng / gãy vuông góc). Ghi chú người dùng
        /// CHƯA kéo / sửa → đóng lại vân tay sau khi áp: ⟳ vẫn vẽ lại từ dữ liệu (thiết lập đã nằm trong bộ).
        /// </summary>
        internal void ApplyNoteEdit(ObjectId textId, ObjectId leaderId, string? text, string? arrow, string? shape)
        {
            if (text != null && !textId.IsNull && !textId.IsErased && _tr.GetObject(textId, OpenMode.ForWrite, false, true) is DBText label
                && DeployRepresentation.Read(label) is DeployTag textTag)
            {
                bool untouched = textTag.Fingerprint == DeployRepresentation.Fingerprint(label);
                label.TextString = text;
                if (label.HorizontalMode != TextHorizontalMode.TextLeft)
                {
                    label.AdjustAlignment(_db);
                }

                DeployTag next = textTag.WithNote(DeployNoteRules.Memory(NoteEnd(label), text));
                DeployRepresentation.Write(label, untouched ? next.WithFingerprint(DeployRepresentation.Fingerprint(label)).WithSig(string.Empty) : next);
            }

            if ((arrow == null && shape == null) || leaderId.IsNull || leaderId.IsErased || !(_tr.GetObject(leaderId, OpenMode.ForWrite, false, true) is Leader leader)
                || !(DeployRepresentation.Read(leader) is DeployTag tag))
            {
                return;
            }

            bool fresh = tag.Fingerprint == DeployRepresentation.Fingerprint(leader);
            if (arrow != null)
            {
                SetNoteArrow(leader, arrow);
            }

            if (shape != null && leader.NumVertices >= 2)
            {
                Point3d first = leader.VertexAt(0);
                Point3d end = leader.VertexAt(leader.NumVertices - 1);
                if (shape == DeployNoteRules.ShapeStraight)
                {
                    while (leader.NumVertices > 2)
                    {
                        leader.RemoveLastVertex(); // bỏ điểm gãy → thẳng từ chấm tới đầu ngoài
                        leader.SetVertexAt(leader.NumVertices - 1, end);
                    }
                }
                else if (shape == DeployNoteRules.ShapeSquare && leader.NumVertices == 2 && Math.Abs(first.Y - end.Y) > TPArch.Core.Geometry.Tolerance.Length
                    && Math.Abs(first.X - end.X) > TPArch.Core.Geometry.Tolerance.Length)
                {
                    leader.SetVertexAt(1, new Point3d(first.X, end.Y, first.Z)); // gãy vuông góc: thẳng đứng từ chấm rồi ngang ra đầu ngoài
                    leader.AppendVertex(end);
                }
            }

            try
            {
                leader.EvaluateLeader();
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // AutoCAD tự tính lại lúc vẽ.
            }

            if (fresh)
            {
                DeployRepresentation.Write(leader, tag.WithFingerprint(DeployRepresentation.Fingerprint(leader)).WithSig(string.Empty));
            }
        }

        /// <summary>Đầu leader ghi chú: chấm (theo kiểu dim TPA_TK_LEADER) / mũi tên đặc / gạch chéo / không đầu — ghi đè trên chính Leader (Properties thấy, đối tác đổi được).</summary>
        private void SetNoteArrow(Leader leader, string arrow)
        {
            if (arrow != DeployNoteRules.ArrowClosed && leader.DimensionStyleName.EndsWith("_F", StringComparison.Ordinal))
            {
                leader.DimensionStyle = EnsureLeaderStyle(leader.Dimscale > 0 ? leader.Dimscale : 1, DeployMarkupRules.LeaderDotPaper); // rời mũi tên đặc → về kiểu chấm thường (cỡ đầu 1 mm)
            }

            if (arrow == DeployNoteRules.ArrowNone)
            {
                leader.HasArrowHead = false;
                return;
            }

            leader.HasArrowHead = true;
            if (arrow == DeployNoteRules.ArrowDot || string.IsNullOrEmpty(arrow))
            {
                ObjectId dot = ArrowBlocks.Get(_tr, _db, ArrowBlocks.Dot);
                leader.Dimldrblk = dot.IsNull ? FallbackDot() : dot;
                return;
            }

            if (arrow == DeployNoteRules.ArrowClosed)
            {
                // Mũi tên đặc = kiểu dim riêng không gán đầu (bỏ ghi đè Null có thể chỉ trả về đầu chấm của kiểu chung).
                leader.DimensionStyle = EnsureLeaderStyle(leader.Dimscale > 0 ? leader.Dimscale : 1, DeployMarkupRules.LeaderDotPaper * 2.5, closed: true);
                leader.Dimldrblk = ObjectId.Null;
                return;
            }

            string block = DeployNoteRules.ArrowBlock(arrow);
            ObjectId id = ArrowBlocks.Get(_tr, _db, block);
            if (id.IsNull)
            {
                Warnings.Add("Không tạo được đầu leader \"" + block + "\" — giữ đầu cũ.");
                return;
            }

            leader.Dimldrblk = id;
        }

        /// <summary>
        /// Kiểu dim của leader triển khai: đầu Dot cỡ <paramref name="arrowPaper"/> mm giấy, màu theo layer. Có rồi thì dùng nguyên —
        /// người dùng / đối tác chỉnh kiểu này thì giữ. AutoCAD không tạo được <c>_DOT</c> (bảng block đang mở trong giao dịch, bản vẽ không đang mở) → chấm của tool.
        /// </summary>
        private ObjectId EnsureLeaderStyle(double scale, double arrowPaper, bool closed = false)
        {
            string name = "TPA_TK_LEADER_" + scale.ToString("0.##", CultureInfo.InvariantCulture) + (closed ? "_F" : string.Empty); // _F: mũi tên đặc (ghi chú vật liệu)
            var table = (DimStyleTable)_tr.GetObject(_db.DimStyleTableId, OpenMode.ForRead);
            if (table.Has(name))
            {
                return table[name];
            }

            ObjectId dot = closed ? ObjectId.Null : ArrowBlocks.Get(_tr, _db, ArrowBlocks.Dot);
            if (dot.IsNull && !closed)
            {
                dot = FallbackDot();
            }

            var style = new DimStyleTableRecord
            {
                Name = name,
                Dimscale = scale,
                Dimasz = arrowPaper,
                Dimtsz = 0,
                Dimtxt = 2.0,
                Dimgap = 0.6,
                Dimtxsty = _db.Textstyle,
                Dimclrd = Color.FromColorIndex(ColorMethod.ByLayer, 256),
                Dimclre = Color.FromColorIndex(ColorMethod.ByLayer, 256),
                Dimclrt = Color.FromColorIndex(ColorMethod.ByLayer, 256),
            };
            if (!dot.IsNull)
            {
                style.Dimldrblk = dot;
            }

            table.UpgradeOpen();
            ObjectId id = table.Add(style);
            _tr.AddNewlyCreatedDBObject(style, true);
            return id;
        }

        /// <summary>Chấm tròn đặc của tool (block mũi tên tự định nghĩa <c>TPA_TK_CHAM</c>, đường kính 1, layer 0 ByBlock) — dự phòng khi không có <c>_DOT</c>.</summary>
        private ObjectId FallbackDot()
        {
            const string name = "TPA_TK_CHAM";
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            ObjectId found = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(_tr, _db, name); // tên theo mã dự án (27/11)
            if (!found.IsNull)
            {
                return found;
            }

            table.UpgradeOpen();
            var block = new BlockTableRecord { Name = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Real(_tr, _db, name), Comments = "TP-Arch: đầu leader chấm tròn (dùng khi bản vẽ chưa có mũi tên Dot của AutoCAD)." };
            ObjectId id = table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);
            var dot = new Polyline();
            dot.SetDatabaseDefaults(_db);
            dot.AddVertexAt(0, new Point2d(-0.25, 0), 1, 0.5, 0.5);
            dot.AddVertexAt(1, new Point2d(0.25, 0), 1, 0.5, 0.5);
            dot.Closed = true;
            dot.LayerId = _db.LayerZero;
            _tr.AppendTo(block, dot);
            dot.ColorIndex = 0; // ByBlock
            return id;
        }

        private static Segment2 Shift(Segment2 s, Vector2 o) => new Segment2(s.Start + o, s.End + o);

        /// <param name="role">Vai trò layer (<see cref="DeployLine.LayerRole"/>: sàn / dầm / cửa… theo bảng ⚙ Tiêu chuẩn); null = theo loại nét.</param>
        private Entity Stroke(BlockTableRecord space, Entity entity, DeployStroke kind, double scale, string? role = null)
        {
            Append(space, entity, DeployLayer(role ?? kind.ToString()));
            if (kind == DeployStroke.Hidden || kind == DeployStroke.Axis || kind == DeployStroke.Frame || role == DeployLayers.CeilingLed) // Frame: nét đứt bao phòng trên mặt bằng gốc (V3); nét khe LED theo kiểu nét của layer
            {
                LayerLinetypeScales.Set(_tr, entity, Math.Max(1, scale * 0.5));
            }

            return entity;
        }

        private Entity? Fill(BlockTableRecord space, DeployHatch hatch, Vector2 o, double viewScale)
        {
            List<IReadOnlyList<Vector2>> loops = hatch.Loops.Select(l => (IReadOnlyList<Vector2>)l.Select(p => p + o).ToList()).ToList();
            if (loops.Count == 0)
            {
                return null;
            }

            if (hatch.Solid)
            {
                IReadOnlyList<Vector2> p = loops[0];
                if (p.Count < 3)
                {
                    return null;
                }

                return Append(space, new Solid(p[0].ToPoint3d(), p[1].ToPoint3d(), p[2].ToPoint3d(), p[2].ToPoint3d()), DeployLayer(DeployLayers.Text));
            }

            if (string.IsNullOrWhiteSpace(hatch.Pattern))
            {
                return null;
            }

            try
            {
                // Tỉ lệ tự tính theo mật độ trên giấy + tỷ lệ RIÊNG của khung nhìn (1:20 / 1:50…) — ADR-0018.
                double hatchScale = hatch.FixedScale && hatch.Scale > 0 ? hatch.Scale // mẫu cửa: mật độ như mẫu vẽ
                    : HatchPatternCatalog.ScaleFor(_db, hatch.Pattern, hatch.PaperSpacing, viewScale, hatch.Scale > 0 ? hatch.Scale : 1);
                Vector2? middle = hatch.MaterialId == RoomDeployRules.HangerHatchId ? (loops[0].Aggregate((a, b) => a + b) * (1.0 / loops[0].Count)) : (Vector2?)null; // mảng ty treo hẹp vẫn có một nét ở giữa
                Hatch h = _tr.AppendHatch(space, loops, hatch.Pattern, hatchScale, DeployLayer(DeployLayers.Hatch), hatch.Angle, origin: middle); // góc: hatch ty treo trần xoay 45° (24/11)
                _capture?.Add(h);
                return h;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                Warnings.Add($"Không hatch được vật liệu \"{hatch.MaterialId}\" (mẫu \"{hatch.Pattern}\" không có trong máy hoặc vùng lỗi) — chỉ vẽ viền.");
                return null;
            }
        }

        /// <summary>Độ dày + nét riêng của polyline (nét đứt bao phòng — V4b ⚙): rỗng / 0 / 256 = giữ theo loại nét (layer viền, tỉ lệ nét tự).</summary>
        private Entity Styled(Entity entity, DeployPolyline source)
        {
            if (entity is Polyline polyline && source.Width > 0)
            {
                polyline.ConstantWidth = source.Width;
            }

            if (!(source.Line is DeployLineStyle line))
            {
                return entity;
            }

            if (entity is Polyline curve)
            {
                curve.Plinegen = true; // mẫu nét chạy liền qua đỉnh / cung bo góc
            }

            // Layer mặc định = layer viền của bảng ⚙ Tiêu chuẩn (đã gán ở Stroke — người dùng 28/11: "lấy layer trong bảng thiết lập làm mặc định nét đứt bao phòng"). Tên cũ
            // "TPA_TK_VIEN" (mặc định trước đây, còn nhớ trên máy) = mặc định. Layer đã chọn mà bản vẽ không có (kiểu nhớ từ bản vẽ khác) → giữ layer theo bảng, không báo.
            if (line.Layer.Length > 0 && !string.Equals(line.Layer, DeployFrameSettings.DefaultLayer, StringComparison.OrdinalIgnoreCase))
            {
                var layers = (LayerTable)_tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
                if (layers.Has(line.Layer) && !layers[line.Layer].IsErased)
                {
                    entity.LayerId = layers[line.Layer];
                }
            }

            if (string.Equals(line.Linetype, "Continuous", StringComparison.OrdinalIgnoreCase))
            {
                entity.LinetypeId = SymbolUtilityServices.GetLinetypeContinuousId(_db);
            }
            else if (line.Linetype.Length > 0 && EnsureLinetype(line.Linetype) is ObjectId linetype)
            {
                entity.LinetypeId = linetype;
            }

            if (line.LinetypeScale > 0)
            {
                LayerLinetypeScales.Set(_tr, entity, line.LinetypeScale);
            }

            if (line.Color != DeployLineStyle.ByLayer)
            {
                entity.Color = Color.FromColorIndex(ColorMethod.ByAci, line.Color);
            }

            return entity;
        }

        /// <summary>Vùng che (wipeout) của hốc trên nền; bản AutoCAD không tạo được wipeout → bỏ, ghi cảnh báo.</summary>
        private Entity? MaskEntity(BlockTableRecord space, DeployMask mask, Vector2 o)
        {
            try
            {
                var points = new Point2dCollection();
                foreach (Vector2 p in mask.Points.Concat(new[] { mask.Points[0] }))
                {
                    points.Add(new Point2d(p.X + o.X, p.Y + o.Y));
                }

                var wipeout = new Wipeout();
                wipeout.SetDatabaseDefaults(_db);
                wipeout.SetFrom(points, Vector3d.ZAxis);
                return Append(space, wipeout, DeployLayer(nameof(DeployStroke.Visible)));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                Warnings.Add($"Chưa che được miệng hốc trên mặt bằng triển khai ({ex.ErrorStatus}).");
                return null;
            }
        }

        private static Polyline Poly(DeployPolyline source, Vector2 o)
        {
            var polyline = new Polyline();
            for (int i = 0; i < source.Points.Count; i++)
            {
                Vector2 p = source.Points[i] + o;
                polyline.AddVertexAt(i, new Point2d(p.X, p.Y), i < source.Bulges.Count ? source.Bulges[i] : 0, 0, 0);
            }

            polyline.Closed = source.Closed;
            return polyline;
        }

        /// <summary>Viền bao: polyline kín, layer / màu / nét in / kiểu nét / tỷ lệ nét theo thiết lập viền (TK11).</summary>
        private Entity FrameEntity(BlockTableRecord space, DeployPolyline frame, Vector2 o, DeployFrameSettings settings, double scale)
        {
            Polyline polyline = Poly(frame, o);
            ObjectId layer = SymbolTables.EnsureLayer(_tr, _db, settings.Layer, (short)settings.Color);
            Append(space, polyline, layer);
            polyline.Color = Color.FromColorIndex(ColorMethod.ByAci, (short)settings.Color);
            polyline.LineWeight = ToLineWeight(settings.LineWeight);
            if (EnsureLinetype(settings.Linetype) is ObjectId linetype)
            {
                polyline.LinetypeId = linetype;
            }

            LayerLinetypeScales.Set(_tr, polyline, settings.LinetypeScale > 0 ? settings.LinetypeScale : Math.Max(1, scale * 0.5));
            if (frame.Width > 0)
            {
                polyline.ConstantWidth = frame.Width; // bề dày đều theo mm giấy × tỷ lệ (TK13)
            }

            return polyline;
        }

        private Entity Text(BlockTableRecord space, string value, Vector2 at, double height, double rotation, bool left = false)
        {
            var text = new DBText
            {
                TextString = value,
                Height = height,
                Rotation = rotation,
                HorizontalMode = left ? TextHorizontalMode.TextLeft : TextHorizontalMode.TextCenter,
                VerticalMode = TextVerticalMode.TextVerticalMid,
            };
            Append(space, text, DeployLayer(DeployLayers.Text));
            text.AlignmentPoint = at.ToPoint3d();
            text.AdjustAlignment(_db);
            return text;
        }

        private Entity Append(BlockTableRecord space, Entity entity, ObjectId layer)
        {
            Add(space, entity, layer);
            return entity;
        }

        /// <summary>Layer theo vai trò (tạo lần đầu với màu / nét in / kiểu nét chuẩn TK10; có rồi → giữ chỉnh của người dùng).</summary>
        private ObjectId DeployLayer(string role)
        {
            // Bảng layer công ty (07/11): bản vẽ có layer chuẩn cho vai trò này → dùng nó (đủ màu / nét / độ dày); chưa có → TPA_TK_* như cũ.
            DeployLayerStyle style = DeployLayers.For(role);
            if (DeployLayers.SettingsLayerFor(role) is string settingsId && _settings.FindLayer(settingsId) is LayerDefinition standard)
            {
                ObjectId standardId = SymbolTables.EnsureLayer(_tr, _db, standard);
                if (role == DeployLayers.CeilingCurtain || role == DeployLayers.CeilingLed)
                {
                    UpgradeDefaultColor(standardId, style); // bản vẽ đã có layer / bảng layer lưu màu mặc định cũ
                }

                return standardId;
            }

            var layers = (LayerTable)_tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
            bool existed = layers.Has(style.Name);
            ObjectId id = SymbolTables.EnsureLayer(_tr, _db, style.Name, style.Color);
            if (existed)
            {
                UpgradeDefaultColor(id, style);
            }

            if (!existed)
            {
                var layer = (LayerTableRecord)_tr.GetObject(id, OpenMode.ForWrite);
                layer.LineWeight = ToLineWeight(style.LineWeight);
                if (style.Linetype.Length > 0 && EnsureLinetype(style.Linetype) is ObjectId linetype)
                {
                    layer.LinetypeObjectId = linetype;
                }
            }

            return id;
        }

        /// <summary>Layer còn màu mặc định CŨ → màu mặc định mới (TK13, 30/11); người dùng đã đổi màu khác thì giữ.</summary>
        private void UpgradeDefaultColor(ObjectId id, DeployLayerStyle style)
        {
            if (style.PreviousColor <= 0)
            {
                return;
            }

            var current = (LayerTableRecord)_tr.GetObject(id, OpenMode.ForRead);
            if (current.Color.IsByAci && current.Color.ColorIndex == style.PreviousColor)
            {
                current.UpgradeOpen();
                current.Color = Color.FromColorIndex(ColorMethod.ByAci, style.Color);
            }
        }

        private ObjectId? EnsureLinetype(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || string.Equals(name, "CONTINUOUS", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var table = (LinetypeTable)_tr.GetObject(_db.LinetypeTableId, OpenMode.ForRead);
            if (!table.Has(name))
            {
                try
                {
                    _db.LoadLineTypeFile(name, _db.Measurement == MeasurementValue.Metric ? "acadiso.lin" : "acad.lin");
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    return null;
                }

                table = (LinetypeTable)_tr.GetObject(_db.LinetypeTableId, OpenMode.ForRead);
            }

            return table.Has(name) ? table[name] : (ObjectId?)null;
        }

        private static LineWeight ToLineWeight(int hundredths)
        {
            int[] steps = { 0, 5, 9, 13, 15, 18, 20, 25, 30, 35, 40, 50, 53, 60, 70, 80, 90, 100, 106, 120, 140, 158, 200, 211 };
            int best = steps.OrderBy(s => Math.Abs(s - hundredths)).First();
            return (LineWeight)best;
        }

        // ---------- Gom dữ liệu ----------

        /// <summary>
        /// Gom phòng + tường cùng tầng quanh phòng + khối cột / dầm / sàn + cửa + đồ nội thất + vật liệu / cấu tạo / lanh tô + lưới + cos tầng trên; phòng không còn → null.
        /// </summary>
        /// <param name="draft">Phòng chưa ghi vào bản vẽ / đang sửa trên bảng (toạ độ thật); null = đọc phòng <see cref="RoomDeploy.RoomId"/>.</param>
        internal RoomDeploySource? ReadDeploySource(RoomDeploy deploy, Room? draft = null)
        {
            long mark = PerfStats.Now;
            Room? world = draft ?? ReadRooms().FirstOrDefault(r => r.Id == deploy.RoomId);
            Stats?.Add("n.phong", ref mark);
            if (world is null || world.Boundary.Count < 3)
            {
                string name = string.IsNullOrWhiteSpace(deploy.Title) ? "Bộ triển khai phòng" : $"Bộ triển khai \"{deploy.Title}\"";
                Warnings.Add($"{name}: phòng đã xóa — giữ hình cũ (xóa neo + nét của bộ hoặc triển khai lại).");
                return null;
            }

            (ObjectId Id, PlacedGrid Grid)? gridEntry = GridEntryAt(world.Label);
            PlacedGrid? grid = gridEntry?.Grid;
            var source = new RoomDeploySource { Room = world, Grid = grid };
            if (gridEntry != null)
            {
                ReadGroupBlocks(source, world, gridEntry.Value.Id.Handle.Value);
            }

            Stats?.Add("n.luoi", ref mark);

            Room model = world.Clone();
            model.Boundary = world.Boundary.Select(v => source.ToModel(new Vector2(v.X, v.Y))).Select(p => new RoomVertex(p.X, p.Y)).ToList();
            Vector2 label = source.ToModel(world.Label);
            model.LabelX = label.X;
            model.LabelY = label.Y;
            model.SkirtingRuns = world.SkirtingRuns?.Select(r => r.Map(source.ToModel)).ToList();
            model.CorniceRuns = world.CorniceRuns?.Select(r => r.Map(source.ToModel)).ToList();
            model.CurtainRuns = world.CurtainRuns?.Select(r => r.Map(source.ToModel)).ToList(); // trần nâng cao (29/11): toạ độ phòng → toạ độ lưới của bộ
            model.CeilingZones = world.CeilingZones?.Select(z => z.Map(source.ToModel)).ToList();
            model.CurtainSlots = world.CurtainSlots?.Select(s => s.Map(source.ToModel)).ToList();
            model.LedLines = world.LedLines?.Select(l => l.Map(source.ToModel)).ToList();

            List<Vector2> boundary = world.Points.ToList();
            double reach = 3000;
            double minX = boundary.Min(p => p.X) - reach;
            double maxX = boundary.Max(p => p.X) + reach;
            double minY = boundary.Min(p => p.Y) - reach;
            double maxY = boundary.Max(p => p.Y) + reach;
            List<Wall> allWalls = ReadWorldWalls();
            Stats?.Add("n.tuong", ref mark);
            var outlineWalls = new List<Wall>();
            var partnerColumns = new List<SectionSolid>();
            if (deploy.PartnerBase)
            {
                allWalls.AddRange(PartnerWalls(source, world, outlineWalls, partnerColumns)); // nền đối tác: tường ngầm suy từ biên phòng + nét đối tác (không vẽ lên nền)
            }

            // Xét cả ĐOẠN tường, không chỉ đỉnh (ảnh thử 27/11: tường bao dài chạy sát phòng nhưng đỉnh ở góc nhà bị bỏ → nét đứt cắt vào tường, mặt cắt thiếu tường).
            List<Wall> nearWalls = allWalls.Where(w => RoomDeployRules.SameLevel(world, w) && Polyline2.TouchesBox(w.Points, w.Closed, new Vector2(minX, minY), new Vector2(maxX, maxY))).ToList();
            List<PlacedNiche> niches = ReadNiches().Where(n => n.Origin.X >= minX && n.Origin.X <= maxX && n.Origin.Y >= minY && n.Origin.Y <= maxY).ToList();
            if (niches.Count > 0)
            {
                // Hốc tường (spec walls/niche.md): gắn vào BẢN CHÉP tường quanh phòng (bản đọc chung của bộ nhớ mô hình không đổi) → mặt bằng khoét, mặt cắt / mặt đứng có hốc.
                nearWalls = nearWalls.Select(w => JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(w))).ToList();
                NicheRules.Attach(nearWalls, niches);
            }

            if (!deploy.PartnerBase)
            {
                // X5: xref đã chuẩn hóa có tường quanh phòng → mặt bằng = bản chèn xref cắt theo đường bao (xref đổi → hình đổi); biến đổi bản chèn vào dấu nguồn.
                foreach (XrefModel xref in SharedXrefs().Where(x => XrefModelRules.Serves(x.Walls, world.LevelId, new Vector2(minX, minY), new Vector2(maxX, maxY))))
                {
                    if (!source.Xrefs.ContainsKey(xref.Name))
                    {
                        source.Xrefs[xref.Name] = xref;
                        source.GroupNames[GroupBlockGroups.Xref(xref.Name)] = string.Join(",", xref.Transform.ToArray().Select(v => Math.Round(v, 4).ToString(CultureInfo.InvariantCulture)));
                    }
                }
            }

            Stats?.Add("n.xref", ref mark);
            List<DoorType> doorTypes = ReadDoorTypes();
            List<RoomOpening> openings = RoomDeployRules.Openings(world, nearWalls, o =>
                    DoorTypeRules.Find(doorTypes, o.TypeId)?.Code ?? (string.IsNullOrWhiteSpace(o.Name) ? string.Empty : o.Name))
                .Select(o => o.Map(source.ToModel)).ToList();
            List<Wall> modelWalls = nearWalls.Select(w =>
            {
                Wall copy = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(w));
                if (grid != null)
                {
                    WallTransform.Apply(copy, source.ToModel, mirrored: false);
                }

                return copy;
            }).ToList();

            Stats?.Add("n.cua", ref mark);
            BuildingLevel? level = _project.Levels.FirstOrDefault(l => l.Id == world.LevelId);
            double? above = level is null ? null : ProjectRules.Above(_project, level)?.Elevation;
            List<SectionSolid> localSolids = LocalSolids(useGrids: grid != null, out _);
            Stats?.Add("n.k.khoi", ref mark);
            List<DeployFurniture> furniture = ReadFurniture(source, minX, minY, maxX, maxY);
            Stats?.Add("n.k.do", ref mark);
            double wallMargin = WallMargin(world, nearWalls); // = mọi tường (tường sát biên phòng ≤ 30 mm luôn nằm trong vùng quanh phòng 3 m) — xét cả công trình mất 11 ms mỗi bộ (16/12)
            Stats?.Add("n.k.cachTuong", ref mark);
            source.Input = new RoomDeployInput
            {
                Room = model,
                Solids = localSolids.Concat(partnerColumns.Select(c => grid is null ? c
                    : new SectionSolid(c.Kind, c.Footprint.Select(source.ToModel).ToList(), c.Bottom, c.Top).From(c.SourceKind, c.SourceId))).ToList(),
                Openings = openings,
                Walls = modelWalls,
                Furniture = furniture,
                Materials = _settings.Materials.ToList(),
                Construction = _settings.Construction ?? new ConstructionSettings(),
                Lintel = ReadLintel(),
                Grid = grid?.System,
                SymbolOf = id => _settings.FindDoorType(id)?.Symbol ?? DoorSymbol.Guess(id),
                CodeOf = o => DoorTypeRules.Find(doorTypes, o.TypeId)?.Code ?? (string.IsNullOrWhiteSpace(o.Name) ? string.Empty : o.Name),
                UpperLevelElevation = above,
                WallMargin = wallMargin,
                LevelName = level?.Name ?? string.Empty,
                UpperLevelName = level is null ? string.Empty : ProjectRules.Above(_project, level)?.Name ?? string.Empty,
                GroupBlocks = source.GroupBlocks.Keys.ToList(),
                PartnerBase = source.Partner != null,
                Xrefs = source.Xrefs.Keys.ToList(),
                OutlineWalls = outlineWalls.Select(w =>
                {
                    Wall copy = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(w));
                    if (grid != null)
                    {
                        WallTransform.Apply(copy, source.ToModel, mirrored: false);
                    }

                    return copy;
                }).ToList(),
                MarkupScale = _settings.DrawingScale > 0 ? _settings.DrawingScale : 100, // = RoomDeployMarkupRenderer.MarkupScale (nét đứt mặt bằng gốc)
                ElevItem = DrawingElevItemOrShared(deploy.Markup), // ký hiệu hướng nhìn giống mặt bằng gốc, hoặc mẫu riêng "Chỉ bản vẽ này" (24/11)
                Moldings = ReadMoldings().Where(m => MoldingRooms.IsOf(m.Molding, m.Edge, m.Closed, world))
                    .Select(m => new DeployMolding(MoldingRooms.InRoom(m.Molding, world), m.Edge, m.Closed).Map(source.ToModel)).ToList(), // chỉ trần Phòng thay phào (CT3, 21/12)
            };

            Stats?.Add("n.khoi", ref mark);
            source.TemplateList = ViewTemplateStore.Read(_tr, _db, out _);
            source.Templates = source.TemplateList.Select(t => (t.Id, t.Name)).ToList();
            source.Input.CeilingPlanIds = source.TemplateList.Where(t => t.Overlay == ViewOverlays.Ceiling).Select(t => t.Id).ToList(); // mặt bằng trần: nét trần luôn hiện
            Stats?.Add("n.mau", ref mark);
            return source;
        }

        /// <summary>
        /// Nền đối tác (27/11): đọc nét đối tác (layer đã chỉ) → tường ngầm mỗi cạnh biên phòng, bề dày đo từ nét song song; cao theo tầng của phòng. Ghi thiết lập + dấu
        /// nội dung vào <paramref name="source"/> (dấu vào dấu nguồn — đối tác sửa nét → bộ vẽ lại).
        /// </summary>
        private List<Wall> PartnerWalls(RoomDeploySource source, Room world, List<Wall> outline, List<SectionSolid> columns)
        {
            PartnerBaseSettings settings = PartnerBaseStore.Read(_tr, _db);
            PartnerBaseReader scan = PartnerBaseReader.Scan(_tr, _db, settings);
            PartnerOpeningCodes.Assign(settings, PartnerRooms.OpeningWidths(scan.Outline)); // mã theo bề rộng (30/11) — tính lại như nhau mỗi lần, lưu ở lần ghi thiết lập sau
            source.Partner = settings;
            (Vector2 lo, Vector2 hi) = (new Vector2(world.Points.Min(p => p.X) - 3000, world.Points.Min(p => p.Y) - 3000),
                new Vector2(world.Points.Max(p => p.X) + 3000, world.Points.Max(p => p.Y) + 3000));
            source.GroupNames[GroupBlockGroups.PartnerBase] = "nen:" + scan.HashIn(lo, hi) // chỉ nét quanh phòng: đối tác sửa phòng khác không vẽ lại bộ này
                + "|" + JsonCodec.Serialize(settings.OpeningTypes) // sửa mẫu cửa → bộ vẽ lại
                + "|" + JsonCodec.Serialize(settings.OpeningOverrides) + "|" + JsonCodec.Serialize(settings.ManualOpenings); // sửa riêng / ô bấm 2 mép (đợt 2b)
            BuildingLevel? level = _project.Levels.FirstOrDefault(l => l.Id == world.LevelId);
            double bottom = level?.Elevation ?? world.LevelElevation;
            double height = level is null ? 3000 : ProjectRules.WallHeight(_project, level) ?? ProjectRules.ToLevelSettings(_project, level).UpperSlabElevation - bottom;
            // Cạnh dọc mặt cột (gờ cột) cũng là mặt tường — xét cả đường bao cột. Bề dày tường (dim, mặt cắt) = chuỗi nét tường; đường bao = chuỗi cả nét cột (bao trọn cột — 27/11).
            List<Segment2> faces = scan.Outline.Walls.Concat(scan.Outline.Columns.SelectMany(c => Polyline2.Segments(c, true))).ToList();
            List<Wall> walls = PartnerRooms.Walls(world.Id, world.Points, faces, settings.FallbackThickness, world.LevelId ?? string.Empty);
            foreach (Wall wall in walls)
            {
                var a = new Vector2(wall.Path[0].X, wall.Path[0].Y);
                var b = new Vector2(wall.Path[1].X, wall.Path[1].Y);
                if (PartnerRooms.Thickness(a, b, scan.Outline.Walls) is double core)
                {
                    wall.Thickness = core; // mặt cột nhô không làm tường dày lên
                }
            }

            outline.AddRange(PartnerRooms.OutlineWalls(walls, faces));

            // Cột của đối tác (layer cột đã chỉ) quanh phòng = KHỐI CỘT như cột mô hình (28/11 — "mất hatch cột"; tận dụng đường cột có sẵn): mặt bằng phòng hatch bê tông + nét cắt,
            // mặt cắt cắt / thấy cột. Toạ độ thật; ReadDeploySource đổi sang toạ độ mô hình như khối khác.
            double columnTop = level is null ? bottom + height : ProjectRules.Above(_project, level)?.Elevation ?? bottom + height;
            int index = 0;
            foreach (List<Vector2> column in scan.Outline.Columns.Where(c => c != null && c.Count >= 3))
            {
                if (column.All(p => p.X < lo.X || p.X > hi.X || p.Y < lo.Y || p.Y > hi.Y))
                {
                    continue;
                }

                columns.Add(new SectionSolid(SolidKinds.Column, column.ToList(), bottom, columnTop).From(SolidKinds.Column, "nen:col:" + (index++).ToString(CultureInfo.InvariantCulture)));
            }

            // Vật liệu / hatch theo KIỂU TƯỜNG của bảng triển khai (như phòng nháp dựng tường thật — người dùng 28/11: "tận dụng những gì đã làm trước đó"); kiểu chưa có vật
            // liệu → tường gạch dùng sẵn (PartnerRooms.Walls). Bề dày vẫn đo từ nét đối tác.
            List<WallType> types = ReadWallTypes();
            // Kiểu tường chọn ở mini panel Tường nền (C1c, lưu trong bản vẽ) → kiểu của bảng triển khai → kiểu đầu.
            string typeId = settings.WallTypeId.Length > 0 && types.Any(t => t.Id == settings.WallTypeId)
                ? settings.WallTypeId
                : TPArch.UI.State.ToolState.GetString("deploy.wallType", string.Empty);
            WallType? type = types.FirstOrDefault(t => t.Id == typeId) ?? types.FirstOrDefault();
            foreach (Wall wall in walls)
            {
                wall.BaseElevation = bottom;
                wall.Height = height;
                wall.HeightMode = WallHeightMode.Manual;
                if (type != null && type.MaterialId.Length > 0)
                {
                    wall.MaterialId = type.MaterialId;
                    wall.Hatch = type.Hatch;
                }
            }

            source.GroupNames[GroupBlockGroups.PartnerBase] += "|" + (type?.Id ?? string.Empty) + ":" + (type?.MaterialId ?? string.Empty) + ":" + (type?.Hatch ?? true);
            source.GroupNames[GroupBlockGroups.PartnerFurniture] = source.GroupNames[GroupBlockGroups.PartnerBase];

            // Đợt 2: ô cửa = khe tường bắc cầu trên cạnh phòng; loại / cao / bậu theo mẫu block đã hỏi (mẫu chưa hỏi → cửa đi mặc định).
            PartnerRooms.PlaceOpenings(walls, scan.Outline, settings.OpeningTypes, new List<PartnerOpening>(), settings.OpeningOverrides);
            return walls;
        }

        /// <summary>Block nhóm của tầng phòng trên lưới <paramref name="gridHandle"/> (ADR-0022 B4); đang mở sửa → bản chụp (nếu còn).</summary>
        private void ReadGroupBlocks(RoomDeploySource source, Room world, long gridHandle)
        {
            if (string.IsNullOrEmpty(world.LevelId))
            {
                return;
            }

            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            foreach ((ObjectId id, GroupBlockData data) in GroupBlockSpaces.Standing(_tr, _db))
            {
                if (data.GridHandle != gridHandle || !string.Equals(data.LevelId, world.LevelId, StringComparison.Ordinal) || string.IsNullOrEmpty(data.Group))
                {
                    continue;
                }

                ObjectId target = id;
                if (data.Editing && !string.IsNullOrEmpty(data.Snapshot) && table.Has(data.Snapshot) && !table[data.Snapshot].IsErased)
                {
                    target = table[data.Snapshot];
                }

                source.GroupBlocks[data.Group] = target;
                source.GroupNames[data.Group] = ((BlockTableRecord)_tr.GetObject(id, OpenMode.ForRead)).Name;
            }
        }

        /// <summary>
        /// Bản chèn block nhóm vào mặt bằng triển khai (ADR-0022 B4): cùng biến đổi với nét của hình (thật → mô hình theo lưới → cục bộ → chỗ đặt), XCLIP theo đường bao.
        /// Người không có tool sửa trong block (REFEDIT / BEDIT) → hình này đổi theo. Nhóm xref: chèn THẲNG xref (02/12 — "mặt bằng trích đoạn phải chính là xref đó luôn").
        /// </summary>
        private Entity? GroupInsert(BlockTableRecord space, RoomViewDrawing view, string group, Vector2 o, RoomDeploySource source, double scale)
        {
            ObjectId blockId = ObjectId.Null;
            if ((group == GroupBlockGroups.PartnerBase || group == GroupBlockGroups.PartnerFurniture) && source.Partner != null)
            {
                (ObjectId walls, ObjectId furniture) = PartnerBaseReader.EnsureBlocks(_tr, _db, source.Partner, _base); // nét đối tác chép, layer chuẩn (câu 7); 2 block (C1a)
                blockId = group == GroupBlockGroups.PartnerBase ? walls : furniture;
            }
            else if (source.GroupBlocks.TryGetValue(group, out ObjectId groupId))
            {
                blockId = groupId;
            }

            XrefModel? xref = null;
            if (GroupBlockGroups.XrefName(group) is string xrefName && source.Xrefs.TryGetValue(xrefName, out xref))
            {
                blockId = xref.BlockId;
            }

            if (view.Clip is null || blockId.IsNull || blockId.IsErased)
            {
                return null;
            }

            var record = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead);
            Vector2 baseModel = source.ToModel(new Vector2(record.Origin.X, record.Origin.Y));
            double k = view.Magnify > 0 ? view.Magnify : 1; // hình phóng (R3b): chèn block nhóm × hệ số, gốc mô hình giữ
            Vector2 at = o + ((baseModel - view.ModelOrigin) * k);
            var reference = new BlockReference(at.ToPoint3d(), blockId) { Rotation = -source.ModelAngle, ScaleFactors = new Scale3d(k) };
            reference.SetDatabaseDefaults(_db);
            if (xref != null)
            {
                // Toạ độ xref → file tổng (bản chèn gốc) → giấy (gốc file tổng đặt tại zero, xoay ngược lưới, × hệ số phóng).
                Vector2 zero = o + ((source.ToModel(Vector2.Zero) - view.ModelOrigin) * k);
                reference.BlockTransform = Matrix3d.Displacement(zero.ToPoint3d().GetAsVector()) * Matrix3d.Rotation(-source.ModelAngle, Vector3d.ZAxis, Point3d.Origin)
                    * Matrix3d.Scaling(k, Point3d.Origin) * xref.Transform;
            }

            reference.LayerId = _db.LayerZero;
            _tr.AppendTo(space, reference); // không qua Add → không vào _capture (bản này bị thay bằng bản chép bên dưới)
            reference.SetByLayer();
            try
            {
                Matrix3d toBlock = reference.BlockTransform.Inverse();
                Clip(reference, DeployMarkupRules.Flatten(view.Clip, scale * 0.05).Select(p => // cùng sai số với đầu nét trục ở Core
                {
                    Point3d q = (p + o).ToPoint3d().TransformBy(toBlock);
                    return new Vector2(q.X, q.Y);
                }).ToList());
                Entity clipped = CloneClipped(space, reference);
                if (xref != null)
                {
                    XrefModels.DropWrapper(_tr, _db, xref.Name); // bộ vẽ bằng bản trước 02/12 (lượt 2)
                }

                return clipped;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                // Không để lại bản chèn KHÔNG cắt (cả mặt bằng tầng) trong bộ.
                if (!reference.IsErased)
                {
                    reference.Erase();
                }

                string name = GroupBlockGroups.XrefName(group) is string xrefBlock ? "xref " + xrefBlock : "block " + group;
                Warnings.Add($"Chưa chèn được {name} vào mặt bằng triển khai ({ex.ErrorStatus}).");
                return null;
            }
        }

        /// <summary>
        /// Mặt bằng chuyển sang block nhóm (B4) mà bộ cũ còn nét tường / cửa / cột / đồ sửa tay (đang giữ) → nét đó nay nằm trong block, giữ lại sẽ chồng lên bản chèn → xóa,
        /// trả số nét bỏ. Nét trục / dim / ký hiệu sửa tay vẫn giữ.
        /// </summary>
        private int DropReplacedEdits(RoomDeployDrawing drawing, Dictionary<string, long> kept, RoomDeploySource source)
        {
            var modelKinds = new HashSet<string>(StringComparer.Ordinal) { SolidKinds.Wall, SolidKinds.Column, "opening", "furniture" };
            int dropped = 0;
            foreach (RoomViewDrawing view in drawing.Views.Where(v => v.Groups.Count > 0 || UsesSectionBlock(v, source)))
            {
                bool section = UsesSectionBlock(view, source); // mặt cắt (B5): mọi nét / hatch (trừ trục) nay trong block
                string[] prefixes = { view.Key + "/L/", view.Key + "/H/", view.Key + "/B/", view.Key + "/P/" };
                foreach (KeyValuePair<string, long> item in kept.Where(k => prefixes.Any(p => k.Key.StartsWith(p, StringComparison.Ordinal))).ToList())
                {
                    if (_db.TryGetObjectId(new Handle(item.Value), out ObjectId id) && !id.IsErased && _tr.GetObject(id, OpenMode.ForWrite, false, true) is Entity entity
                        && DeployRepresentation.Read(entity) is DeployTag tag
                        && (section ? tag.Role != nameof(DeployStroke.Axis) && tag.Role != nameof(DeployStroke.Frame) : modelKinds.Contains(tag.SourceKind) && !item.Key.StartsWith(view.Key + "/P/", StringComparison.Ordinal)))
                    {
                        entity.Erase();
                        kept.Remove(item.Key);
                        dropped++;
                    }
                }
            }

            return dropped;
        }

        /// <summary>Đồ nội thất quanh phòng: khung bao (toạ độ mô hình) + cách chèn lại block.</summary>
        private List<DeployFurniture> ReadFurniture(RoomDeploySource source, double minX, double minY, double maxX, double maxY)
        {
            var result = new List<DeployFurniture>();
            List<FurnitureEntry> entries = _model is null ? ScanFurniture(minX, minY, maxX, maxY) : _model.Furniture ??= ScanFurniture(double.MinValue, double.MinValue, double.MaxValue, double.MaxValue);
            foreach (FurnitureEntry entry in entries)
            {
                if (entry.X < minX || entry.X > maxX || entry.Y < minY || entry.Y > maxY)
                {
                    continue;
                }

                Furniture data = entry.Data;
                Extents3d extents = entry.Extents;
                string furnitureId = string.IsNullOrEmpty(data.Id) ? entry.Handle : data.Id;
                var item = new DeployFurniture
                {
                    Id = furnitureId,
                    Name = data.Name,
                    Position = new Vector2(entry.X, entry.Y),
                    Rotation = entry.Rotation,
                    ScaleX = entry.ScaleX,
                    ScaleY = entry.ScaleY,
                };
                item.Footprint.AddRange(new[]
                {
                    new Vector2(extents.MinPoint.X, extents.MinPoint.Y), new Vector2(extents.MaxPoint.X, extents.MinPoint.Y),
                    new Vector2(extents.MaxPoint.X, extents.MaxPoint.Y), new Vector2(extents.MinPoint.X, extents.MaxPoint.Y),
                });
                result.Add(item.Map(source.ToModel, -source.ModelAngle));
                source.FurnitureBlocks[furnitureId] = entry.BlockId;
            }

            return result;
        }

        /// <summary>Đồ nội thất (bản chèn có dữ liệu đồ) có điểm chèn trong khung — Model + block nhóm (ADR-0022).</summary>
        private List<FurnitureEntry> ScanFurniture(double minX, double minY, double maxX, double maxY)
        {
            var result = new List<FurnitureEntry>();
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(_tr, _db))
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)_tr.GetObject(id, OpenMode.ForRead);
                if (reference.ExtensionDictionary.IsNull || reference.Position.X < minX || reference.Position.X > maxX || reference.Position.Y < minY || reference.Position.Y > maxY)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
                if (!FurnitureStorage.IsFurniture(envelope))
                {
                    continue;
                }

                try
                {
                    result.Add(new FurnitureEntry(FurnitureStorage.Serializer.Unwrap(envelope!), reference.BlockTableRecord, reference, reference.GeometricExtents));
                }
                catch (System.Exception)
                {
                    // Dữ liệu hỏng / không có khung bao: bỏ qua đồ này.
                }
            }

            return result;
        }

        private LintelSettings? ReadLintel()
        {
            try
            {
                DataEnvelope? envelope = EnvelopeStore.ReadNamed(_tr, _db, LintelStorage.Key);
                return envelope != null && string.Equals(envelope.Type, LintelStorage.DataType, StringComparison.Ordinal)
                    ? LintelStorage.Serializer.Unwrap(envelope)
                    : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Dấu dữ liệu nguồn của bộ (phòng, tường, cửa, cột / dầm / sàn trong vùng, đồ, cấu tạo, cos trên) — khác → bộ cần vẽ lại.</summary>
        internal static string SourceHash(RoomDeploySource source)
        {
            RoomDeployInput input = source.Input;
            var sb = new StringBuilder();
            Room hashed = JsonCodec.Deserialize<Room>(JsonCodec.Serialize(input.Room));
            hashed.LevelMarkHandle = string.Empty; // handle cos mặt bằng gốc đổi không làm bộ triển khai cũ
            hashed.LabelX = 0; // dời tag phòng (13/12: "tên phòng phải được di chuyển tự do, không giật lag") — hình triển khai không dùng điểm tag gốc
            hashed.LabelY = 0;
            hashed.TagLayer = null; // layer của tag, ai giữ cạnh nào: không phải hình của phòng
            hashed.CadSides = false;
            sb.Append(JsonCodec.Serialize(hashed));
            foreach (Wall wall in input.Walls)
            {
                sb.Append(JsonCodec.Serialize(wall));
            }

            (double x0, double y0, double x1, double y1) = (input.Room.Points.Min(p => p.X) - 3000, input.Room.Points.Min(p => p.Y) - 3000,
                input.Room.Points.Max(p => p.X) + 3000, input.Room.Points.Max(p => p.Y) + 3000);
            foreach (SectionSolid solid in input.Solids.Where(s => s.Kind != SolidKinds.Wall && Polyline2.TouchesBox(s.Footprint, true, new Vector2(x0, y0), new Vector2(x1, y1)))) // dầm / sàn dài chạy ngang phòng (27/11)
            {
                sb.Append(solid.Kind).Append(solid.SourceId).Append(Math.Round(solid.Bottom)).Append(Math.Round(solid.Top));
                foreach (Vector2 p in solid.Footprint)
                {
                    sb.Append(Math.Round(p.X)).Append(',').Append(Math.Round(p.Y)).Append(';');
                }
            }

            foreach (DeployFurniture item in input.Furniture)
            {
                sb.Append(item.Id).Append(Math.Round(item.Position.X)).Append(Math.Round(item.Position.Y)).Append(Math.Round(item.Rotation, 4));
                if (item.ScaleX * item.ScaleY < 0)
                {
                    sb.Append('m'); // lật gương (23/12): chỉ món đang lật mới thêm dấu — bộ cũ không phải vẽ lại
                }
            }

            sb.Append(input.UpperLevelElevation?.ToString(CultureInfo.InvariantCulture) ?? "-");
            sb.Append(JsonCodec.Serialize(input.Construction));
            foreach (MaterialDefinition material in input.Materials)
            {
                sb.Append(material.Id).Append(material.Hatch).Append(material.HatchScale.ToString(CultureInfo.InvariantCulture))
                    .Append('/').Append(material.HatchSpacing.ToString(CultureInfo.InvariantCulture));
            }

            sb.Append(input.Lintel is null ? "-" : JsonCodec.Serialize(input.Lintel));
            sb.Append("|matcat2511h|tagv3|lintel2511|slab2611|hole2611|seen2711|cut2711|edge2711|pline2811|shape2811|span2811|part2811|ceil2911|ceil2911b|ceil2911c|ceil3011|led3011"); // 30/11 (ceil3011): mép sau mặt trần không vẽ, dim trên theo trần, cửa mặt đứng chỉ biên dạng. // 29/11 (ceil2911c): khe LED hiện đúng rộng + dây LED mặt cắt, vùng tròn giữ cung. 29/11 (ceil2911b): khung xương theo profile, dây LED trong máng, bỏ nét thấy trùng máng. 29/11 (ceil): trần nâng cao — mặt bằng trần có nét giật cấp / khe + chữ cao trần. // 28/11 (part): sàn / trần / lớp sàn mặt cắt mỗi loại một nguồn (mini panel riêng). 28/11: nét cửa + khối cắt = polyline kín, bỏ bậu cửa sổ, bỏ nét trùng, tường nền đối tác theo kiểu tường. // 26/11: sàn mặt cắt mang mã sàn gốc (R6); mặt cắt qua lỗ thủng có dim bậu / đỉnh + nét má. Mặt cắt theo quy chuẩn chung (24/11: viền = nét đứt bao phòng, dim → bóng block chung, ghi chú căn trái, layer theo bảng, sàn đúng chỗ, cửa + lanh tô, trục cao độ, trần thạch cao; 25/11: hatch hiện lại, khung / kính / cánh ở tường cắt qua cửa, dầm nhìn thấy = nét thấy, vữa bọc cửa / mặt dầm, sàn dừng ở mặt kết cấu, lanh tô 100) — bộ cũ vẽ lại một lần
            sb.Append("|vien2411b:").Append(input.MarkupScale.ToString(CultureInfo.InvariantCulture)); // viền = nét đứt tại đường bao (24/11) — bộ cũ vẽ lại một lần; tỷ lệ nét đứt gốc
            if (input.Walls.Any(w => w.IsFree)
                || input.Solids.Any(s => s.Kind == SolidKinds.Column && !RoomDeployRules.IsPartnerColumn(s) && Polyline2.TouchesBox(s.Footprint, true, new Vector2(x0, y0), new Vector2(x1, y1))))
            {
                sb.Append("|vien0612"); // viền bao trọn cột giáp phòng + theo hình thật tường vùng tự do (06/12, RoomDeployRules.WallFaces) — CHỈ bộ có cột / tường vùng tự do quanh phòng vẽ lại một lần
            }

            if (input.Openings.Any(o => o.Style?.Samples?.Count > 0))
            {
                sb.Append("|door1112"); // 11/12: hình dời nguyên mà vài chữ lệch thêm bị coi là sửa tay cả hình → cửa theo mẫu kẹt bản cũ — CHỈ bộ có cửa theo mẫu vẽ lại một lần
            }

            if (source.Xrefs.Count > 0)
            {
                sb.Append("|xref0212b"); // hình không có đồ (trần, lát sàn) vẽ từ dữ liệu thay bản chèn xref (02/12) — bộ trên xref cũ vẽ lại một lần
            }

            foreach (DeployMolding molding in input.Moldings)
            {
                // Chỉ trần Phòng (CT3, 21/12): đổi chỉ / mép → vẽ lại bộ của phòng đó (bộ không có chỉ giữ mã cũ).
                sb.Append("|ct:").Append(JsonCodec.Serialize(molding.Molding)).Append(molding.Closed ? 'c' : 'o');
                foreach (Vector2 p in molding.Edge)
                {
                    sb.Append(Math.Round(p.X)).Append(',').Append(Math.Round(p.Y)).Append(';');
                }
            }

            foreach (KeyValuePair<string, string> group in source.GroupNames)
            {
                sb.Append("|g:").Append(group.Key).Append('=').Append(group.Value); // đóng / trả block tầng → vẽ lại theo cách mới (B4)
            }

            return DeployFingerprint.Hash(sb.ToString());
        }

        private static List<string> SourceIds(RoomDeploySource source) =>
            new[] { source.Room.Id }.Concat(source.Input.Walls.Select(w => w.Id)).Concat(source.Input.Furniture.Select(f => f.Id))
                .Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();

        /// <summary>Phòng theo mã (toạ độ thật như dữ liệu đã lưu); null = không còn.</summary>
        internal Room? ReadRoom(string roomId) => ReadRooms().FirstOrDefault(r => r.Id == roomId);

        /// <summary>Phòng chứa điểm (cùng tầng nếu có tầng).</summary>
        internal Room? RoomAt(Vector2 point, string? levelId) =>
            ReadRooms().FirstOrDefault(r => r.Boundary.Count >= 3 && (string.IsNullOrEmpty(levelId) || string.IsNullOrEmpty(r.LevelId) || r.LevelId == levelId)
                && RoomRules.Covers(r, point));

        internal string NextRoomNumber() => RoomRules.NextNumber(ReadRooms().Select(r => r.Number));

        /// <summary>Phòng (toạ độ thật) đã có mặt tường sát biên chưa — polyline mới chưa có tường → bảng hỏi dựng tường bao.</summary>
        internal bool HasWallsAround(Room room) => WallMargin(room, ReadWorldWalls(), out bool found) > 0 && found;

        /// <summary>
        /// Phòng nằm trên mặt bằng của một xref có tường tool (bất kể tầng) — KHÔNG dựng tường tool đè lên xref (03/12: "tool không lấy mặt bằng gốc mà tự vẽ ra"). Tường
        /// xref không đọc được thì báo, không tự vẽ thay.
        /// </summary>
        internal bool OnXref(Room room)
        {
            if (room?.Boundary is null || room.Boundary.Count < 3)
            {
                return false;
            }

            const double margin = 1000; // tường bao sát biên phòng (dày tới ~ 1 m)
            var min = new Vector2(room.Boundary.Min(p => p.X) - margin, room.Boundary.Min(p => p.Y) - margin);
            var max = new Vector2(room.Boundary.Max(p => p.X) + margin, room.Boundary.Max(p => p.Y) + margin);
            return SharedXrefs().Any(x => XrefModelRules.Serves(x.Walls, null, min, max));
        }

        /// <summary>Tầng <paramref name="levelId"/> có tường tool nào không (rỗng = mọi tầng) — không có → bấm phòng dò trên nét đối tác (27/11).</summary>
        internal bool AnyToolWalls(string? levelId) =>
            ReadWorldWalls().Any(w => string.IsNullOrEmpty(levelId) || string.IsNullOrEmpty(w.LevelId) || w.LevelId == levelId);

        /// <summary>Bề dày tường dày nhất có mặt tường sát biên phòng (≤ 30 mm); không có → 200.</summary>
        private static double WallMargin(Room room, IEnumerable<Wall> walls) => WallMargin(room, walls, out _);

        private static double WallMargin(Room room, IEnumerable<Wall> walls, out bool found)
        {
            List<Segment2> edges = Polyline2.Segments(room.Points, true);
            double best = 0;
            foreach (Wall wall in walls)
            {
                if (wall.Thickness <= best || !RoomDeployRules.SameLevel(room, wall))
                {
                    continue;
                }

                if (RoomRules.FaceLines(wall).Any(f => edges.Any(e => e.DistanceTo(f.Start) <= 30 || e.DistanceTo(f.End) <= 30)))
                {
                    best = wall.Thickness;
                }
            }

            found = best > 0;
            return best > 0 ? Math.Min(best, 600) : 200;
        }

        /// <summary>Mọi tường cấp ngoài cùng trong Model (toạ độ thật).</summary>
        private List<Wall> ReadWorldWalls()
        {
            if (_model is null)
            {
                return ScanWorldWalls();
            }

            _model.Walls ??= ScanWorldWalls();
            return new List<Wall>(_model.Walls); // danh sách mới: người gọi thêm tường ngầm nền đối tác; tường được chép (JSON) trước khi đổi toạ độ
        }

        /// <summary>
        /// Mọi hốc tường (polyline hốc ở Model + block nhóm) + hốc trong XREF đã chuẩn hóa (toạ độ file tổng — 18/12: hốc đặt trong file xref mặt bằng, tường xref đã vào
        /// <see cref="ScanWorldWalls"/>) — nhớ trong vòng xét nhiều bộ.
        /// </summary>
        private List<PlacedNiche> ReadNiches()
        {
            if (_model?.Niches != null)
            {
                return _model.Niches;
            }

            List<PlacedNiche> niches = TPArch.Cad.AutoCAD.Walls.NicheEntities.AllPlaced(_tr, _db);
            niches.AddRange(XrefModels.Read(_tr, _db).SelectMany(x => x.Niches));
            if (_model != null)
            {
                _model.Niches = niches;
            }

            return niches;
        }

        /// <summary>Chỉ trần mặt bằng gắn phòng ở Model (CT3) — nhớ trong vòng xét nhiều bộ.</summary>
        private List<(CeilingMolding Molding, List<Vector2> Edge, bool Closed)> ReadMoldings()
        {
            if (_model?.Moldings != null)
            {
                return _model.Moldings;
            }

            List<(CeilingMolding Molding, List<Vector2> Edge, bool Closed)> moldings = TPArch.Cad.AutoCAD.Interior.MoldingEntities.AllPlan(_tr, _db);
            if (_model != null)
            {
                _model.Moldings = moldings;
            }

            return moldings;
        }

        private List<Wall> ScanWorldWalls()
        {
            var walls = new List<Wall>();
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass curveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve)); // tường nét rời: nét tim (ADR-0021)
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(_tr, _db)) // + block nhóm (ADR-0022)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass) && !id.ObjectClass.IsDerivedFrom(curveClass))
                {
                    continue;
                }

                var reference = (Entity)_tr.GetObject(id, OpenMode.ForRead);
                if (reference.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
                if (WallStorage.IsWall(envelope))
                {
                    try
                    {
                        walls.Add(WallStorage.Serializer.Unwrap(envelope!));
                    }
                    catch (System.Exception)
                    {
                        // Hỏng / bản mới hơn: bỏ qua.
                    }
                }
            }

            walls.AddRange(XrefModels.Walls(_tr, _db)); // X5: tường trong xref đã chuẩn hóa (toạ độ file tổng, tầng theo xref)
            return walls;
        }
    }
}
