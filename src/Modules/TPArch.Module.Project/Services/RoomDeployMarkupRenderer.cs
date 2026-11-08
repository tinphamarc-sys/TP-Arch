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
                    entity.UpgradeOpen();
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
        internal void RedrawMarkup(BlockReference reference, RoomDeploy deploy)
        {
            RoomDeploySource? source = ReadDeploySource(deploy);
            if (source is null)
            {
                return;
            }

            AdoptMarkup(deploy, discardEdits: false);
            var stale = new List<long>();
            var kept = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (long handle in deploy.Handles)
            {
                if (!(OpenMarkup(deploy, handle, blocksOnly: false) is { } found))
                {
                    continue;
                }

                (Entity entity, DeployTag tag) = found;
                if (tag.Fingerprint != DeployRepresentation.Fingerprint(entity))
                {
                    kept[tag.Key] = handle; // nét đứt đã kéo grip → giữ (TK6)
                    continue;
                }

                entity.UpgradeOpen();
                entity.Erase();
                stale.Add(handle);
            }

            deploy.Handles = deploy.Handles.Where(h => !stale.Contains(h)).ToList();
            deploy.Handles.AddRange(DrawMarkup(deploy, source, reference.OwnerId, kept));
            EnvelopeStore.Write(_tr, reference, RoomDeployStorage.Serializer.Wrap(deploy));
        }

        /// <summary>Ký hiệu mặt bằng gốc bị dời / sửa chữ, hoặc số hiệu khung bản vẽ đổi (đánh số lại) → cần vẽ lại. Chỉ đọc (làm trên bản sao).</summary>
        private bool MarkupChanged(RoomDeploy deploy)
        {
            if (!deploy.Markup.Enabled)
            {
                return false;
            }

            RoomDeploy probe = deploy.Clone();
            bool changed = false;
            foreach (long handle in deploy.Handles)
            {
                if (OpenMarkup(deploy, handle, blocksOnly: true) is { } found && found.Entity is BlockReference reference)
                {
                    changed |= ReadMarkupSymbol(probe, reference, found.Tag);
                }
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
            if (!markup.Enabled || room.Points.Count < 3)
            {
                return handles;
            }

            if (markup.Number <= 0)
            {
                markup.Number = DeployMarkupRules.NextNumber(ViewReader.All(_tr, _db).RoomDeploys.Where(d => d.Deploy.Id != deploy.Id).Select(d => d.Deploy.Markup.Number));
            }

            double scale = _settings.DrawingScale > 0 ? _settings.DrawingScale : 100;
            var input = new DeployMarkupInput
            {
                Room = room.Points.ToList(),
                WallMargin = source.Input.WallMargin,
                TagAt = room.Label,
                TagLines = RoomRules.TagLines(room),
                TextHeight = _settings.PaperTextHeightMm * scale,
                AutoSheet = SheetNumberOf(deploy),
            };
            foreach (DeployFurniture item in source.Input.Furniture.Where(f => f.Footprint.Count >= 3))
            {
                input.Obstacles.Add(item.Footprint.Select(source.ToWorld).ToList()); // ký hiệu hướng nhìn không đè giường / tủ (ảnh 08/11)
            }

            foreach (RoomDeployElevation elevation in DeployMarkupRules.Shown(deploy.Elevations))
            {
                input.Elevations.Add((elevation.Name, elevation.LookAngle + source.ModelAngle)); // hướng nhìn trong toạ độ lưới → toạ độ thật
            }

            DeployMarkupDrawing result = DeployMarkupRules.Build(input, markup);
            var space = (BlockTableRecord)_tr.GetObject(ownerId, OpenMode.ForWrite);
            DrawView(space, result.View, deploy, scale, Vector2.Zero, kept, handles, source);
            return handles;
        }

        /// <summary>Nét markup của bộ này theo handle (mở được cả trên layer khóa); không phải → null.</summary>
        private (Entity Entity, DeployTag Tag)? OpenMarkup(RoomDeploy deploy, long handle, bool blocksOnly)
        {
            if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased
                || (blocksOnly && !id.ObjectClass.IsDerivedFrom(BlockReferenceClass)) // lọc trước khi mở (bộ theo dõi gọi lúc rảnh)
                || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity)
                || !(DeployRepresentation.Read(entity) is DeployTag tag)
                || tag.DeployId != deploy.Id || tag.SourceKind != DeployMarkupRules.SourceKind
                || !IsLoose(entity)) // nét trong định nghĩa block (bản vẽ lỗi trước 08/11) — bỏ qua
            {
                return null;
            }

            return (entity, tag);
        }

        /// <summary>Đọc một ký hiệu (chỗ + chữ thuộc tính) vào <paramref name="deploy"/>. true = người dùng đã đổi gì đó.</summary>
        private bool ReadMarkupSymbol(RoomDeploy deploy, BlockReference reference, DeployTag tag)
        {
            var at = new Vector2(reference.Position.X, reference.Position.Y);
            Dictionary<string, string> values = Attributes(reference);
            if (tag.SourceId == DeployMarkupRules.ElevId)
            {
                var names = new List<string?>();
                for (int i = 1; i <= DeployMarkupRules.Shown(deploy.Elevations).Count; i++)
                {
                    names.Add(values.TryGetValue("HUONG" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), out string? name) ? name : null);
                }

                bool renamed = DeployMarkupRules.AdoptElevationNames(deploy.Elevations, names); // sửa chữ A → A1 = đổi tên mặt cắt
                return DeployMarkupRules.AdoptElevation(deploy.Markup, at) | renamed;
            }

            if (tag.SourceId != DeployMarkupRules.CalloutId)
            {
                return false;
            }

            values.TryGetValue(DeployMarkupRules.DetailTag, out string? detail);
            values.TryGetValue(DeployMarkupRules.SheetTag, out string? sheet);
            return DeployMarkupRules.AdoptCallout(deploy.Markup, at, detail, sheet);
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
