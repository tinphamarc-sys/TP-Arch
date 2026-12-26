using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Sheets;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Ký hiệu của bộ triển khai trên MẶT BẰNG GỐC (workflow v2 V3, người dùng chốt 08/11): nét đứt ôm phòng, ký hiệu hướng nhìn, ký hiệu trích đoạn + leader — đối tượng rời có
    /// thẻ TPA_REPR (nguồn <see cref="DeployMarkupRules.SourceKind"/>) vẽ ở TOẠ ĐỘ THẬT (không dời theo neo). Hình học ở Core <see cref="DeployMarkupRules"/>. Người dùng dời
    /// ký hiệu / sửa chữ thuộc tính → ⟳ đọc lại vào bộ (chỗ, số trích đoạn, tên mặt cắt) rồi vẽ lại (leader nối tới chỗ mới); nét đứt kéo grip → giữ như nét sửa tay (TK6).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private static readonly RXClass BlockReferenceClass = RXObject.GetClass(typeof(BlockReference));

        /// <summary>Thư viện mẫu tự vẽ (đọc một lần cho mỗi lần vẽ).</summary>
        private DeploySymbolLibraryData? _symbolLibrary;

        /// <summary>
        /// Trước khi vẽ lại: đọc chỗ / chữ người dùng đã đổi trên ký hiệu hướng nhìn + trích đoạn vào <paramref name="deploy"/>, rồi XÓA hai ký hiệu đó (vẽ lại ở chỗ mới, không
        /// coi là nét sửa tay). <paramref name="discardEdits"/> ("Vẽ lại cả nét sửa tay") → bỏ chỗ / chữ đã sửa. Ký hiệu đã tắt → xóa mọi nét markup kể cả nét đã sửa tay.
        /// </summary>
        private void AdoptMarkup(RoomDeploy deploy, bool discardEdits)
        {
            if (discardEdits)
            {
                DeployMarkupRules.ResetEdits(deploy.Markup);
            }

            if (!discardEdits)
            {
                foreach (BlockReference symbol in DrawingElevSymbols(deploy))
                {
                    ReadDrawingElevNames(deploy, symbol); // sửa chữ A → A1 trên ký hiệu của trích đoạn = đổi tên mặt cắt (AGENTS.md mục 31)
                }
            }

            var removed = new List<long>();
            foreach (long handle in deploy.Handles)
            {
                if (!(OpenMarkup(deploy, handle, blocksOnly: false) is { } found))
                {
                    continue;
                }

                (Entity entity, DeployTag tag) = found;
                bool symbol = entity is BlockReference;
                if (symbol && !discardEdits && deploy.Markup.Enabled)
                {
                    ReadMarkupSymbol(deploy, (BlockReference)entity, tag);
                }

                if (symbol || !deploy.Markup.Enabled)
                {
                    entity = (Entity)_tr.GetObject(entity.ObjectId, OpenMode.ForWrite, false, true); // layer khóa vẫn xóa được
                    entity.Erase();
                    removed.Add(handle);
                }
            }

            if (removed.Count > 0)
            {
                deploy.Handles = deploy.Handles.Where(h => !removed.Contains(h)).ToList();
            }
        }

        /// <summary>
        /// Chỉ vẽ lại ký hiệu mặt bằng gốc (giữ chỗ / chữ người dùng đã sửa, nét đứt đã kéo grip) rồi ghi lại bộ — dùng ngay sau khi lệnh đặt khung bản vẽ (số hiệu khung có sau
        /// khi tạo bộ).
        /// </summary>
        internal void RedrawMarkup(BlockReference reference, RoomDeploy deploy, bool discardBox = false)
        {
            RoomDeploySource? source = ReadDeploySource(deploy);
            if (source is null)
            {
                return;
            }

            AdoptMarkup(deploy, discardEdits: false);
            if (PendingRenames(reference, deploy).Count > 0)
            {
                UpdateRoomDeploy(reference, deploy, discardBorder: discardBox); // chữ vừa sửa trên ký hiệu là tên mặt cắt mới → hình cũng đổi tên (gồm cả vẽ lại ký hiệu)
                return;
            }

            var stale = new List<long>();
            var kept = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (long handle in deploy.Handles)
            {
                if (!(OpenMarkup(deploy, handle, blocksOnly: false) is { } found))
                {
                    continue;
                }

                (Entity entity, DeployTag tag) = found;
                if (tag.Fingerprint != DeployRepresentation.Fingerprint(entity) && !(discardBox && tag.SourceId == DeployMarkupRules.BoxId)) // đổi số trên panel → bỏ nét kéo tay
                {
                    kept[tag.Key] = handle; // nét đứt đã kéo grip → giữ (TK6)
                    continue;
                }

                entity = (Entity)_tr.GetObject(entity.ObjectId, OpenMode.ForWrite, false, true);
                entity.Erase();
                stale.Add(handle);
            }

            deploy.Handles = deploy.Handles.Where(h => !stale.Contains(h)).ToList();
            BeginItemBook(null, discardEdits: true); // sổ khóa của lần vẽ bộ trước không áp sang đây
            deploy.Handles.AddRange(DrawMarkup(deploy, source, reference.OwnerId, kept));
            EnvelopeStore.Write(_tr, reference, RoomDeployStorage.Serializer.Wrap(deploy));
        }

        /// <summary>
        /// Ký hiệu hướng nhìn trên MẶT BẰNG TRIỂN KHAI bị người dùng dời riêng (không phải dời cả hình) = tay cầm của mặt cắt (AGENTS.md mục 32, R4): chỗ thật mới → ghim chung
        /// (<see cref="DeployMarkup.ElevPinned"/>) → mặt cắt cắt qua đó, ký hiệu mặt bằng gốc cũng về đó; xóa ký hiệu cũ để vẽ lại tại chỗ mới (vẫn của tool — đổi tên / mẫu theo
        /// được). <paramref name="source"/> null = chỉ dò (không ghi). true = có dời.
        /// </summary>
        private bool AdoptDrawingElevMove(RoomDeploy deploy, RoomDeploySource? source)
        {
            foreach (BlockReference symbol in DrawingElevSymbols(deploy))
            {
                if (!(DeployRepresentation.Read(symbol) is DeployTag tag) || tag.View != RoomDeployRules.PlanViewKey || !(tag.Ref is Vector2 at))
                {
                    continue;
                }

                Vector2 move = new Vector2(symbol.Position.X, symbol.Position.Y) - at;
                if (move.Length <= DeployMarkupRules.MoveTolerance)
                {
                    continue;
                }

                List<Vector2> others = PlanDeltas(deploy, symbol.ObjectId);
                if (others.Count == 0)
                {
                    continue; // không nét nào khác của mặt bằng đo được (layer khóa…) → không phân biệt được dời riêng / dời cả hình: giữ như nét sửa tay
                }

                Vector2 own = DeployViewShifts.OwnMove(move, others);
                if (!(DeployMarkupRules.DrawingElevationMoved(deploy.Markup, own) is Vector2 model))
                {
                    continue;
                }

                if (source is null)
                {
                    return true;
                }

                Vector2 world = source.ToWorld(model);
                deploy.Markup.ElevPinned = true;
                deploy.Markup.ElevX = world.X;
                deploy.Markup.ElevY = world.Y;
                long handle = symbol.Handle.Value;
                _tr.GetObject(symbol.ObjectId, OpenMode.ForWrite, false, true).Erase(); // layer khóa vẫn xóa được
                deploy.Handles = deploy.Handles.Where(h => h != handle).ToList();
                return true;
            }

            return false;
        }

        /// <summary>Độ lệch (hiện tại − điểm mốc lúc vẽ) của các nét khác trên mặt bằng triển khai — biết cả hình có bị dời theo không. Chỉ đọc.</summary>
        private List<Vector2> PlanDeltas(RoomDeploy deploy, ObjectId except)
        {
            var deltas = new List<Vector2>();
            foreach (long handle in deploy.Handles)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && id != except && !id.IsErased
                    && _tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity && IsLoose(entity)
                    && DeployRepresentation.Read(entity) is DeployTag tag && tag.DeployId == deploy.Id && tag.View == RoomDeployRules.PlanViewKey
                    && tag.Ref is Vector2 at && Movable(entity) && RefPoint(entity) is Vector2 now)
                {
                    deltas.Add(now - at);
                }
            }

            return deltas;
        }

        /// <summary>Ký hiệu mặt bằng gốc bị dời / sửa chữ, hoặc số hiệu khung bản vẽ đổi (đánh số lại) → cần vẽ lại. Chỉ đọc (làm trên bản sao).</summary>
        private bool MarkupChanged(RoomDeploy deploy)
        {
            RoomDeploy probe = deploy.Clone();
            bool changed = false;
            foreach (BlockReference symbol in DrawingElevSymbols(deploy))
            {
                changed |= ReadDrawingElevNames(probe, symbol); // ký hiệu trên trích đoạn vẽ cả khi tắt ký hiệu mặt bằng gốc
            }

            changed |= AdoptDrawingElevMove(probe, null); // dời ký hiệu trên mặt bằng triển khai → cắt lại ngay sau lệnh MOVE

            if (!deploy.Markup.Enabled || deploy.IsCopy)
            {
                return changed;
            }

            foreach (long handle in deploy.Handles)
            {
                if (OpenMarkup(deploy, handle, blocksOnly: true) is { } found && found.Entity is BlockReference reference)
                {
                    changed |= ReadMarkupSymbol(probe, reference, found.Tag);
                    var record = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                    changed |= DeployMarkupRules.IsOutdatedBlock(found.Tag.SourceId, record.Name); // mẫu ký hiệu cũ (vd. trích đoạn trước 10/11) → ⟳ vẽ theo mẫu mới
                }
            }

            if (!deploy.Markup.BoxHidden && MarkupEntity(deploy, DeployMarkupRules.BoxId).IsNull)
            {
                return true; // phải có nét đứt mà chưa có (dữ liệu trước V4b ẩn theo kiểu chung, hoặc nét bị xóa tay) → vẽ lại
            }

            DeployMarkup markup = probe.Markup;
            return changed || (markup.Drawn && markup.SheetText.Length == 0
                && !string.Equals(DeployMarkupRules.SheetOf(markup, SheetNumberOf(deploy)), markup.LastSheet, StringComparison.Ordinal));
        }

        /// <summary>Vẽ ký hiệu mặt bằng gốc (tắt → không vẽ). Đánh số trích đoạn lần đầu. Trả handle mới.</summary>
        private List<long> DrawMarkup(RoomDeploy deploy, RoomDeploySource source, ObjectId ownerId, Dictionary<string, long> kept)
        {
            var handles = new List<long>();
            DeployMarkup markup = deploy.Markup;
            Room room = source.Room;
            if (!markup.Enabled || deploy.IsCopy || room.Points.Count < 3) // cụm chép: mặt bằng gốc đã có ký hiệu của bộ gốc
            {
                return handles;
            }

            if (markup.Number <= 0)
            {
                markup.Number = DeployMarkupRules.NextNumber(ViewReader.RoomDeploys(_tr, _db).Where(d => d.Deploy.Id != deploy.Id).Select(d => d.Deploy.Markup.Number));
            }

            (DeployMarkupInput input, RoomDeployElevation?[] slots) = MarkupInput(deploy, source);
            markup.LastSlots = slots.Select(e => e?.Name ?? string.Empty).ToList();
            DeployMarkupDrawing result = DeployMarkupRules.Build(input, markup);
            var space = (BlockTableRecord)_tr.GetObject(ownerId, OpenMode.ForWrite);
            DrawView(space, result.View, deploy, MarkupScale, Vector2.Zero, kept, handles, source);
            return handles;
        }

        /// <summary>
        /// Chỗ ký hiệu hướng nhìn trên mặt bằng gốc (toạ độ thật) mà mặt cắt phải cắt qua: đã dời → chỗ đó; chưa dời → chỗ tool SẼ tự đặt (ảnh thử 27/11: lần triển khai đầu mặt
        /// cắt cắt ở giữa phòng còn ký hiệu nằm cạnh tag — đường cắt nhìn thấy qua cửa mà mặt cắt không có cửa, phải dời ký hiệu mới đúng). Không có ký hiệu → null (giữa phòng).
        /// </summary>
        internal Vector2? PlannedElev(RoomDeploy deploy, RoomDeploySource source)
        {
            DeployMarkup? markup = deploy.Markup;
            if (markup is null || !markup.Enabled || source.Room.Points.Count < 3)
            {
                return null;
            }

            if (markup.ElevPinned)
            {
                return markup.Elev;
            }

            (DeployMarkupInput input, _) = MarkupInput(deploy, source);
            DeployMarkupDrawing planned = DeployMarkupRules.Build(input, markup.Clone()); // bản sao: chỉ tính chỗ, không đổi dữ liệu bộ
            return planned.HasElev ? planned.Elev : (Vector2?)null;
        }

        /// <summary>Đầu vào dựng ký hiệu mặt bằng gốc (toạ độ thật) + ô hướng nhìn.</summary>
        private (DeployMarkupInput Input, RoomDeployElevation?[] Slots) MarkupInput(RoomDeploy deploy, RoomDeploySource source)
        {
            DeployMarkup markup = deploy.Markup;
            Room room = source.Room;
            double scale = MarkupScale;
            double axis = DeployMarkupRules.AxisOf(room.Points);
            RoomDeployElevation?[] slots = DeployMarkupRules.Slots(deploy.Elevations, source.ModelAngle, axis); // hướng nhìn toạ độ lưới → toạ độ thật
            var input = new DeployMarkupInput
            {
                Room = room.Points.ToList(),
                WallMargin = source.Input.WallMargin,
                WallFaces = RoomDeployRules.WallFaces(source.Input, source.ToModel), // nét đứt cách đều mặt ngoài từng tường (27/11), bao trọn cột giáp phòng (06/12)
                TagAt = room.Label,
                TagLines = RoomRules.TagLines(room).Take(RoomAttributeTags.Visible.Count).ToList(), // tag v2: tên + diện tích
                TextHeight = _settings.PaperTextHeightMm * scale,
                Scale = scale,
                AxisAngle = axis,
                ElevSlots = DeployMarkupRules.SlotTexts(slots),
                AutoSheet = SheetNumberOf(deploy),
                AutoTitle = DeployMarkupRules.AutoTitle(RoomDeployRules.RoomTitle(room, deploy)),
                ElevItem = MarkupItem(markup, DeploySymbolKinds.Elevation),
                CalloutItem = MarkupItem(markup, DeploySymbolKinds.Callout),
            };
            foreach (DeployFurniture item in source.Input.Furniture.Where(f => f.Footprint.Count >= 3))
            {
                input.Obstacles.Add(item.Footprint.Select(source.ToWorld).ToList()); // ký hiệu hướng nhìn không đè giường / tủ (ảnh 08/11)
            }

            return (input, slots);
        }

        /// <summary>Ký hiệu mặt bằng gốc vừa vẽ của bộ (nét đứt: polyline; hướng nhìn / trích đoạn: block) — để chọn lại sau khi mini panel vẽ lại.</summary>
        internal ObjectId MarkupEntity(RoomDeploy deploy, string kind)
        {
            foreach (long handle in deploy.Handles)
            {
                if (OpenMarkup(deploy, handle, blocksOnly: false) is { } found && found.Tag.SourceId == kind
                    && (kind == DeployMarkupRules.BoxId ? found.Entity is Polyline : found.Entity is BlockReference))
                {
                    return found.Entity.ObjectId;
                }
            }

            return ObjectId.Null;
        }

        /// <summary>Ký hiệu hướng nhìn trên mặt bằng trích đoạn của bộ (vừa vẽ lại) — chọn lại sau khi mini panel đổi.</summary>
        internal ObjectId DrawingElevEntity(RoomDeploy deploy) => DrawingElevSymbols(deploy).Select(r => r.ObjectId).FirstOrDefault();

        /// <summary>Nét markup của bộ này theo handle (mở được cả trên layer khóa); không phải → null.</summary>
        private (Entity Entity, DeployTag Tag)? OpenMarkup(RoomDeploy deploy, long handle, bool blocksOnly)
        {
            if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased
                || (blocksOnly && !id.ObjectClass.IsDerivedFrom(BlockReferenceClass)) // lọc trước khi mở (bộ theo dõi gọi lúc rảnh)
                || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity)
                || !(DeployRepresentation.Read(entity) is DeployTag tag)
                || tag.DeployId != deploy.Id || tag.SourceKind != DeployMarkupRules.SourceKind
                || tag.View != DeployMarkupRules.ViewKey // ký hiệu hướng nhìn trên TRÍCH ĐOẠN (cùng nguồn, hình "plan") — đọc riêng (DrawingElevSymbols), không lấy chỗ của nó
                || !IsLoose(entity)) // nét trong định nghĩa block (bản vẽ lỗi trước 08/11) — bỏ qua
            {
                return null;
            }

            return (entity, tag);
        }

        /// <summary>Đọc một ký hiệu (chỗ + chữ thuộc tính) vào <paramref name="deploy"/>. true = người dùng đã đổi gì đó.</summary>
        private bool ReadMarkupSymbol(RoomDeploy deploy, BlockReference reference, DeployTag tag)
        {
            Dictionary<string, string> values = Attributes(reference);
            if (tag.SourceId == DeployMarkupRules.ElevId)
            {
                DeploySymbolItem? item = ItemOf(reference, DeploySymbolKinds.Elevation, deploy.Markup);
                IReadOnlyList<string> tags = item?.Tags ?? DeployMarkupRules.SlotTags;
                var texts = tags.Select(t => values.TryGetValue(t, out string? text) ? text : null).ToList();
                RoomDeployElevation?[] slots = DeployMarkupRules.SlotsByName(deploy.Markup.LastSlots, deploy.Elevations);
                bool renamed = DeployMarkupRules.AdoptElevationNames(slots, deploy.Elevations, texts); // sửa chữ A → A1 = đổi tên mặt cắt
                return DeployMarkupRules.AdoptElevation(deploy.Markup, CenterOf(reference, item)) | renamed;
            }

            if (tag.SourceId != DeployMarkupRules.CalloutId)
            {
                return false;
            }

            DeploySymbolItem? callout = ItemOf(reference, DeploySymbolKinds.Callout, deploy.Markup);
            string detailTag = callout?.Tags.ElementAtOrDefault(0) ?? DeployMarkupRules.DetailTag;
            string sheetTag = callout?.Tags.ElementAtOrDefault(1) ?? DeployMarkupRules.SheetTag;
            values.TryGetValue(detailTag, out string? detail);
            values.TryGetValue(sheetTag, out string? sheet);
            string? title = null;
            if (callout is null)
            {
                values.TryGetValue(DeployMarkupRules.TitleTag, out title); // mẫu của tool (V4c) — mẫu cũ chưa có tên → null, không nhận
            }

            return DeployMarkupRules.AdoptCallout(deploy.Markup, CenterOf(reference, callout), detail, sheet, title);
        }

        /// <summary>Tỷ lệ mặt bằng gốc (⚙ Tiêu chuẩn).</summary>
        private double MarkupScale => _settings.DrawingScale > 0 ? _settings.DrawingScale : 100;

        /// <summary>Mẫu tự vẽ đang dùng — chỉ khi block đã có trong bản vẽ (ViewUpdater.Prepare nạp từ thư viện); không → null (mẫu của tool).</summary>
        private DeploySymbolItem? MarkupItem(DeployMarkup markup, string kind)
        {
            string block = kind == DeploySymbolKinds.Elevation ? markup.ElevSymbol : markup.CalloutSymbol;
            if (string.IsNullOrEmpty(block) || !((BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead)).Has(block))
            {
                return null;
            }

            // Bản sao lưu trong bộ (bản vẽ) trước; chưa có → thư viện trên máy rồi ghi bản sao vào bộ (ADR-0011: máy khác / đối tác vẫn vẽ đúng).
            _symbolLibrary ??= ProjectRuntime.DeploySymbols.Load();
            return DeployMarkupRules.ResolveItem(markup, kind, _symbolLibrary);
        }

        /// <summary>Ký hiệu hướng nhìn trên mặt bằng TRÍCH ĐOẠN của bộ (nguồn markup / elev, hình khác "markup"). Chỉ đọc.</summary>
        private List<BlockReference> DrawingElevSymbols(RoomDeploy deploy)
        {
            var result = new List<BlockReference>();
            foreach (long handle in deploy.Handles)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && id.ObjectClass.IsDerivedFrom(BlockReferenceClass)
                    && _tr.GetObject(id, OpenMode.ForRead, false, true) is BlockReference reference && IsLoose(reference)
                    && DeployRepresentation.Read(reference) is DeployTag tag && tag.DeployId == deploy.Id && tag.SourceKind == DeployMarkupRules.SourceKind
                    && tag.SourceId == DeployMarkupRules.ElevId && tag.View != DeployMarkupRules.ViewKey)
                {
                    result.Add(reference);
                }
            }

            return result;
        }

        /// <summary>Chữ người dùng sửa trên 4 ô ký hiệu hướng nhìn của trích đoạn → đổi tên mặt cắt (như ký hiệu mặt bằng gốc). true = có đổi.</summary>
        private bool ReadDrawingElevNames(RoomDeploy deploy, BlockReference reference)
        {
            Dictionary<string, string> values = Attributes(reference);
            DeploySymbolItem? item = ItemOf(reference, DeploySymbolKinds.Elevation, deploy.Markup) ?? (deploy.Markup.DrawingElevOwn ? DrawingElevItem(deploy.Markup) : null);
            IReadOnlyList<string> tags = item?.Tags ?? DeployMarkupRules.SlotTags;
            var texts = tags.Select(t => values.TryGetValue(t, out string? text) ? text : null).ToList();
            RoomDeployElevation?[] slots = DeployMarkupRules.SlotsByName(deploy.Markup.DrawingSlots, deploy.Elevations);
            return DeployMarkupRules.AdoptElevationNames(slots, deploy.Elevations, texts);
        }

        /// <summary>
        /// Mẫu hướng nhìn cho mặt bằng trích đoạn: ô "Chỉ bản vẽ này" bật → mẫu riêng (<see cref="DeployMarkup.DrawingElevSymbol"/>); không → CÙNG mẫu với mặt bằng gốc (đồng bộ —
        /// người dùng chốt 24/11). null = mẫu của tool.
        /// </summary>
        internal DeploySymbolItem? DrawingElevItemOrShared(DeployMarkup markup) =>
            markup.DrawingElevOwn ? DrawingElevItem(markup) : MarkupItem(markup, DeploySymbolKinds.Elevation);

        private DeploySymbolItem? DrawingElevItem(DeployMarkup markup)
        {
            if (markup.DrawingElevSymbol.Length == 0)
            {
                return null;
            }

            DeployMarkup probe = markup.Clone();
            probe.ElevSymbol = markup.DrawingElevSymbol;
            probe.ElevItem = markup.DrawingElevItem;
            DeploySymbolItem? item = MarkupItem(probe, DeploySymbolKinds.Elevation);
            markup.DrawingElevItem = probe.ElevItem; // bản sao lưu trong bản vẽ (máy khác / đối tác vẫn vẽ đúng)
            return item;
        }

        /// <summary>Mẫu tự vẽ của block reference đang có (tên block — block động: tên định nghĩa gốc — khớp mẫu đang dùng); không → null.</summary>
        private DeploySymbolItem? ItemOf(BlockReference reference, string kind, DeployMarkup markup)
        {
            string block = kind == DeploySymbolKinds.Elevation ? markup.ElevSymbol : markup.CalloutSymbol;
            if (string.IsNullOrEmpty(block))
            {
                return null;
            }

            ObjectId recordId = reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord;
            var record = (BlockTableRecord)_tr.GetObject(recordId, OpenMode.ForRead);
            return TPArch.Core.Interop.ToolBlockNames.Same(record.Name, block) ? MarkupItem(markup, kind) : null; // tên theo mã dự án (27/11)
        }

        /// <summary>Tâm hình của ký hiệu (mẫu của tool: điểm chèn; block tự vẽ: điểm chèn + tâm hình đã xoay / co giãn).</summary>
        private static Vector2 CenterOf(BlockReference reference, DeploySymbolItem? item)
        {
            var at = new Vector2(reference.Position.X, reference.Position.Y);
            if (item is null)
            {
                return at;
            }

            double k = reference.ScaleFactors.X;
            double c = Math.Cos(reference.Rotation);
            double s = Math.Sin(reference.Rotation);
            var center = new Vector2(item.CenterX * k, item.CenterY * k);
            return at + new Vector2((center.X * c) - (center.Y * s), (center.X * s) + (center.Y * c));
        }

        private Dictionary<string, string> Attributes(BlockReference reference)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId attributeId in reference.AttributeCollection)
            {
                if (!attributeId.IsErased && _tr.GetObject(attributeId, OpenMode.ForRead) is AttributeReference attribute)
                {
                    values[attribute.Tag] = attribute.TextString;
                }
            }

            return values;
        }

        /// <summary>Số hiệu khung bản vẽ chứa mặt bằng triển khai (khung đầu tiên); chưa đặt / đã xóa / dữ liệu hỏng → rỗng.</summary>
        private string SheetNumberOf(RoomDeploy deploy)
        {
            long handle = deploy.SheetHandles.Count > 0 ? deploy.SheetHandles[0] : deploy.SheetHandle;
            if (handle == 0 || !_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return string.Empty;
            }

            try
            {
                DataEnvelope? envelope = EnvelopeStore.Read(_tr, _tr.GetObject(id, OpenMode.ForRead));
                return SheetStorage.IsSheet(envelope) ? SheetStorage.Sheets.Unwrap(envelope!).Number ?? string.Empty : string.Empty;
            }
            catch (System.Exception)
            {
                return string.Empty; // khung hỏng dữ liệu: ký hiệu ghi "—", không làm hỏng ⟳
            }
        }
    }
}
