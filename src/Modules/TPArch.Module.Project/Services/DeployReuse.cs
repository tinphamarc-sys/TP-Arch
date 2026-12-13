using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Chỉ vẽ lại chỗ đổi (AGENTS.md mục 33 — người dùng 29/11): đối tượng cũ chưa bị sửa tay có cùng chữ ký đầu vào (<see cref="DeployItemSignature"/>) với món sắp vẽ →
    /// giữ nguyên, không xóa, không tạo lại, không mở ghi (thẻ không đổi). Chữ ký gồm cả bản build (MVID) nên bản tool mới vẽ lại một lần.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private static readonly string BuildStamp = string.Join("/", new[] { typeof(ViewRenderer), typeof(DeployLine), typeof(EntityFactory) }
            .Select(t => t.Module.ModuleVersionId.ToString("N")));

        /// <summary>Một đối tượng cũ chờ dùng lại.</summary>
        private sealed class Reusable
        {
            public long Handle;
            public int Index;
            public int Count;
            public DeployTag Tag = new DeployTag();

            /// <summary>Đối tượng nằm ở hình người dùng dời nguyên: độ dời so với lúc vẽ (0 = chưa dời).</summary>
            public Vector2 Shift;
        }

        /// <summary>Tiền tố khóa nhóm của đối tượng đã dời theo hình (chỉ khớp chữ ký tính tại gốc hình CŨ — <see cref="DrawView"/>).</summary>
        private const string ShiftedPrefix = "~";

        /// <summary>Chữ ký → nhóm (khóa món cũ) → đối tượng; món nhiều đối tượng (ký hiệu cos) chỉ dùng lại khi đủ cả nhóm.</summary>
        private readonly Dictionary<string, Dictionary<string, List<Reusable>>> _pool = new Dictionary<string, Dictionary<string, List<Reusable>>>(StringComparer.Ordinal);

        /// <summary>Hình người dùng dời nguyên ở lần vẽ lại đang làm → độ dời (chỉ trong <see cref="UpdateRoomDeploy"/>); null = không có.</summary>
        private IReadOnlyDictionary<string, Vector2>? _movedViews;

        /// <summary>Số đối tượng giữ nguyên ở lần vẽ đang làm (ghi log).</summary>
        private int _reusedCount;

        /// <summary>
        /// Đối tượng chưa sửa của bộ có chữ ký → để dành; false = không dùng lại được (xóa như cũ). <paramref name="shift"/> = đối tượng chỉ bị dời theo cả hình (người dùng dời nguyên
        /// hình): để dành riêng, dùng lại tại chỗ đang nằm.
        /// </summary>
        private bool Pool(long handle, DeployTag tag, Vector2? shift = null)
        {
            string[] parts = tag.Sig.Split('/');
            if (parts.Length != 3 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
                || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) || count < 1)
            {
                return false;
            }

            string poolKey = shift.HasValue ? ShiftedPrefix + parts[0] : parts[0];
            if (!_pool.TryGetValue(poolKey, out Dictionary<string, List<Reusable>>? groups))
            {
                _pool[poolKey] = groups = new Dictionary<string, List<Reusable>>(StringComparer.Ordinal);
            }

            string group = count > 1 && tag.Key.EndsWith("." + parts[1], StringComparison.Ordinal) ? tag.Key.Substring(0, tag.Key.Length - parts[1].Length - 1) : tag.Key;
            if (!groups.TryGetValue(group, out List<Reusable>? items))
            {
                groups[group] = items = new List<Reusable>();
            }

            items.Add(new Reusable { Handle = handle, Index = index, Count = count, Tag = tag, Shift = shift ?? Vector2.Zero });
            return true;
        }

        /// <summary>Lấy một nhóm đủ đối tượng theo chữ ký (ưu tiên đúng khóa cũ); null = không có.</summary>
        private List<Reusable>? Take(string signature, string itemKey)
        {
            if (!_pool.TryGetValue(signature, out Dictionary<string, List<Reusable>>? groups))
            {
                return null;
            }

            bool Complete(List<Reusable> items) => items.Count == items[0].Count && items.Select(i => i.Index).Distinct().Count() == items.Count;
            string? key = groups.TryGetValue(itemKey, out List<Reusable>? same) && Complete(same) ? itemKey : groups.Where(g => Complete(g.Value)).Select(g => g.Key).FirstOrDefault();
            if (key is null)
            {
                return null;
            }

            List<Reusable> taken = groups[key].OrderBy(i => i.Index).ToList();
            groups.Remove(key);
            return taken;
        }

        /// <summary>
        /// Gắn khóa / nguồn mới cho đối tượng dùng lại — CHỈ mở ghi khi thẻ thật sự đổi. Đối tượng đã dời theo hình: vân tay + điểm mốc theo chỗ mới, chữ ký tính tại gốc hình mới
        /// (<paramref name="signature"/>) — lần vẽ sau nhận như nét tool vừa vẽ ở đó.
        /// </summary>
        private ObjectId Retag(Reusable item, DeployTag tag, string signature)
        {
            _db.TryGetObjectId(new Handle(item.Handle), out ObjectId id);
            DeployTag next = tag.WithFingerprint(item.Tag.Fingerprint).WithRef(item.Tag.Ref).WithSig(item.Tag.Sig);
            if (item.Shift.Length > 0)
            {
                var entity = (Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                next = tag.WithFingerprint(DeployRepresentation.Fingerprint(entity)).WithRef(item.Tag.Ref is Vector2 at ? at + item.Shift : (Vector2?)null)
                    .WithSig(signature + "/" + item.Index.ToString(CultureInfo.InvariantCulture) + "/" + item.Count.ToString(CultureInfo.InvariantCulture));
            }

            if (!next.ToValues().SequenceEqual(item.Tag.ToValues(), StringComparer.Ordinal))
            {
                DeployRepresentation.Write((Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true), next);
            }

            _reusedCount++;
            return id;
        }

        /// <summary>Xóa đối tượng cũ không món nào dùng lại.</summary>
        private void EraseUnused()
        {
            foreach (Reusable item in _pool.Values.SelectMany(g => g.Values).SelectMany(i => i))
            {
                if (_db.TryGetObjectId(new Handle(item.Handle), out ObjectId id) && !id.IsErased)
                {
                    _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                }
            }

            _pool.Clear();
        }

        /// <summary>Phần chung của chữ ký mọi món trong một hình: bản build, hình, chỗ đặt, tỷ lệ, hệ số phóng, cao chữ, bảng thiết lập.</summary>
        private string ViewStamp(RoomViewDrawing view, double scale, Vector2 o) =>
            DeployItemSignature.Of(BuildStamp, view.Key, scale, view.Magnify, o, _settings.PaperTextHeightMm, DeployFingerprint.Hash(JsonCodec.Serialize(_settings)));

        /// <summary>Có cả đối tượng giữ lại lẫn mới trong một hình → xếp lại đúng thứ tự chồng (mới tạo nằm trên cùng; vữa → gạch → bê tông phải giữ).</summary>
        private void RestoreDrawOrder(BlockTableRecord space, IReadOnlyList<ObjectId> ordered)
        {
            if (ordered.Count < 2)
            {
                return;
            }

            try
            {
                var table = (DrawOrderTable)_tr.GetObject(space.DrawOrderTableId, OpenMode.ForWrite);
                using (var ids = new ObjectIdCollection(ordered.ToArray()))
                {
                    table.SetRelativeDrawOrder(ids);
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Warn("Không xếp lại được thứ tự chồng của hình triển khai: " + ex.Message);
            }
        }
    }
}
