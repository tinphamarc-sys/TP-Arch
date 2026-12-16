using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Sổ khóa món của bộ triển khai (spec <c>deploy-precision.md</c> mục 1, người dùng 16/12): mã cố định theo nội dung (<see cref="DeployItemKeys"/>), nhớ món người dùng XÓA,
    /// bỏ nét sửa tay lỗi thời (món của nó không còn — nguồn đổi), dọn bản trùng mang thẻ bộ mà không nằm trong sổ.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Khóa món đã gọi vẽ ở lần vẽ đang làm (kể cả món bị chặn vì sửa tay / đã xóa).</summary>
        private readonly HashSet<string> _requestedKeys = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Hình đã vẽ ở lần vẽ đang làm.</summary>
        private readonly HashSet<string> _drawnViews = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Handle → khóa món của các đối tượng vẽ / dùng lại ở lần vẽ đang làm.</summary>
        private readonly Dictionary<long, string> _itemBook = new Dictionary<long, string>();

        /// <summary>Khóa món người dùng đã xóa (không vẽ lại) ở lần vẽ đang làm.</summary>
        private readonly HashSet<string> _removedKeys = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Đối tượng mang thẻ bộ triển khai trong bản vẽ theo mã bộ (đọc MỘT lần cho cả lệnh — <see cref="TaggedItems"/>).</summary>
        private Dictionary<string, List<ObjectId>>? _taggedByDeploy;

        /// <summary>Bắt đầu một lần vẽ bộ: xóa sổ tạm; nhận khóa đã xóa của bộ (trừ khi "Vẽ lại cả nét sửa tay").</summary>
        private void BeginItemBook(RoomDeploy? deploy, bool discardEdits)
        {
            _requestedKeys.Clear();
            _drawnViews.Clear();
            _itemBook.Clear();
            _removedKeys.Clear();
            _userDimSkips = 0;
            if (deploy != null && !discardEdits)
            {
                _removedKeys.UnionWith(deploy.RemovedKeys);
            }
        }

        /// <summary>Ghi sổ vào bộ: handle → khóa (món mã nội dung đang có) + khóa đã xóa còn nhớ.</summary>
        private void EndItemBook(RoomDeploy deploy, IEnumerable<long> handles, IReadOnlyDictionary<string, long> kept)
        {
            var live = new HashSet<long>(handles);
            var book = _itemBook.Where(i => live.Contains(i.Key)).ToDictionary(i => i.Key, i => i.Value);
            foreach (KeyValuePair<string, long> item in kept)
            {
                book[item.Value] = DeployItemKeys.ItemKey(item.Key);
            }

            deploy.ItemKeys = DeployItemKeys.WriteBook(book);
            deploy.RemovedKeys = DeployItemKeys.KeepRemoved(_removedKeys, _drawnViews, _requestedKeys);
        }

        /// <summary>Món sắp vẽ: ghi đã gọi; true = bỏ qua vì người dùng đã xóa món này.</summary>
        private bool SkipRemoved(string itemKey)
        {
            _requestedKeys.Add(itemKey);
            return _removedKeys.Contains(itemKey);
        }

        /// <summary>Đối tượng của bộ đã mất (người dùng xóa): khóa theo sổ lần vẽ trước → nhớ (không vẽ lại). Ký hiệu mặt bằng gốc không nhớ (luồng riêng).</summary>
        private void NoteRemoved(Dictionary<long, string>? book, long handle)
        {
            if (book != null && book.TryGetValue(handle, out string? key) && DeployItemKeys.IsContentKey(key)
                && !key.StartsWith(DeployMarkupRules.ViewKey + "/", StringComparison.Ordinal))
            {
                _removedKeys.Add(key);
            }
        }

        /// <summary>
        /// Nét sửa tay mà lần vẽ này KHÔNG còn món cùng khóa (nguồn đổi / mất, hoặc khóa theo thứ tự của bộ vẽ trước 16/12 — có thể đã chặn nhầm món khác) → xóa, trả số đã bỏ.
        /// Chỉ xét hình vừa vẽ; ghi chú / viền / khung / ký hiệu hướng nhìn có khóa cố định → không đụng.
        /// </summary>
        private int DropObsoleteEdits(Dictionary<string, long> kept)
        {
            int dropped = 0;
            foreach (KeyValuePair<string, long> item in kept.ToList())
            {
                string key = DeployItemKeys.ItemKey(item.Key);
                if (!DeployItemKeys.IsDrawnKey(key) || !_drawnViews.Contains(key.Split('/')[0]) || _requestedKeys.Contains(key))
                {
                    continue;
                }

                if (_db.TryGetObjectId(new Handle(item.Value), out ObjectId id) && !id.IsErased)
                {
                    _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                    dropped++;
                }

                kept.Remove(item.Key);
            }

            return dropped;
        }

        /// <summary>
        /// Bản trùng: đối tượng mang thẻ của bộ, không nằm trong sổ bộ (<paramref name="owned"/> — cũ lẫn mới), CHƯA ai sửa (vân tay đúng chỗ tool đặt) → xóa (bộ đã vẽ món của nó).
        /// Đã sửa (người dùng dùng riêng) → để nguyên. Trả số đã xóa.
        /// </summary>
        private int EraseStrays(RoomDeploy deploy, ISet<long> owned)
        {
            int erased = 0;
            foreach (ObjectId id in TaggedItems(deploy.Id))
            {
                if (id.IsErased || owned.Contains(id.Handle.Value) || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity) || !IsLoose(entity)
                    || !(DeployRepresentation.Read(entity) is DeployTag tag) || tag.DeployId != deploy.Id || tag.Fingerprint != DeployRepresentation.Fingerprint(entity))
                {
                    continue;
                }

                _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase(); // cả trên layer khóa
                erased++;
            }

            return erased;
        }

        /// <summary>Handle cũ của bộ đang vẽ lại (bật luật nhường dim — null = lúc tạo bộ / vẽ lại ký hiệu, không xét).</summary>
        private HashSet<long>? _dimOwned;

        /// <summary>Số dim tool nhường dim người dùng ở lần vẽ đang làm (ghi log).</summary>
        private int _userDimSkips;

        /// <summary>Mọi dim thẳng / dim theo hướng trong bản vẽ — đọc MỘT lần cho cả lệnh.</summary>
        private List<(ObjectId Id, DimSpan Span)>? _drawingDims;

        /// <summary>Dim mang thẻ bộ mà đã bị sửa (vân tay khác) — tính khi cần, nhớ cho cả lệnh.</summary>
        private readonly Dictionary<long, bool> _editedDims = new Dictionary<long, bool>();

        private List<DimSpan>? _drawingSpans;

        /// <summary>
        /// Dim tool sắp vẽ chồng lên dim của NGƯỜI DÙNG cùng hàng → true, không vẽ (spec deploy-precision P5-C, 16/12: người dùng tự tách / gộp dim — thử T3: hàng 5546 tách tay
        /// 2700 · 600 · 1500 · 300 · 446,6 bằng cách kéo grip dim tool + chép ra). Dim người dùng = dim không mang thẻ bộ nào, dim sửa tay của bộ này (trong <paramref name="kept"/>
        /// — kể cả mã đời cũ), hoặc dim mang thẻ không thuộc sổ bộ này mà đã sửa (bản chép rồi kéo). Dim tool chưa sửa / vừa vẽ không tính. Dim sửa tay đang chồng → giữ (không
        /// coi là lỗi thời).
        /// </summary>
        private bool UserDimsCover(Vector2 a, Vector2 b, Dictionary<string, long> kept)
        {
            if (_dimOwned is null)
            {
                return false;
            }

            List<(ObjectId Id, DimSpan Span)> dims = DrawingDims();
            _drawingSpans ??= dims.Select(d => d.Span).ToList();
            if (dims.Count == 0 || !(DeployDimCover.Overlap(a, b, (a + b) / 2, _drawingSpans) is List<int> hits))
            {
                return false;
            }

            var keptKeys = new Dictionary<long, string>();
            foreach (KeyValuePair<string, long> item in kept)
            {
                keptKeys[item.Value] = item.Key;
            }

            bool any = false;
            foreach (int i in hits)
            {
                ObjectId id = dims[i].Id;
                long handle = id.Handle.Value;
                if (id.IsErased)
                {
                    continue;
                }

                if (keptKeys.TryGetValue(handle, out string? key))
                {
                    _requestedKeys.Add(DeployItemKeys.ItemKey(key)); // dim kéo grip của bộ vẫn đang dùng → không bỏ như lỗi thời
                    any = true;
                }
                else if (!_dimOwned.Contains(handle) && IsUserDim(id))
                {
                    any = true;
                }
            }

            if (any)
            {
                _userDimSkips++;
            }

            return any;
        }

        /// <summary>Dim không mang thẻ bộ, hoặc mang thẻ mà đã sửa (vân tay khác lúc tool ghi).</summary>
        private bool IsUserDim(ObjectId id)
        {
            long handle = id.Handle.Value;
            if (!_editedDims.TryGetValue(handle, out bool user))
            {
                user = !(_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity) || !(DeployRepresentation.Read(entity) is DeployTag tag) || tag.DeployId.Length == 0
                    || tag.Fingerprint != DeployRepresentation.Fingerprint(entity);
                _editedDims[handle] = user;
            }

            return user;
        }

        private List<(ObjectId Id, DimSpan Span)> DrawingDims()
        {
            if (_drawingDims != null)
            {
                return _drawingDims;
            }

            _drawingDims = new List<(ObjectId, DimSpan)>();
            try
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc is null || doc.Database != _db)
                {
                    return _drawingDims;
                }

                PromptSelectionResult found = doc.Editor.SelectAll(new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "DIMENSION") }));
                if (found.Status != PromptStatus.OK)
                {
                    return _drawingDims;
                }

                foreach (ObjectId id in found.Value.GetObjectIds())
                {
                    switch (_tr.GetObject(id, OpenMode.ForRead, false, true))
                    {
                        case RotatedDimension rotated:
                            _drawingDims.Add((id, new DimSpan(Flat(rotated.XLine1Point), Flat(rotated.XLine2Point), new Vector2(Math.Cos(rotated.Rotation), Math.Sin(rotated.Rotation)),
                                Flat(rotated.DimLinePoint))));
                            break;
                        case AlignedDimension aligned when aligned.XLine1Point.DistanceTo(aligned.XLine2Point) > 1e-6:
                            Vector2 p = Flat(aligned.XLine1Point), q = Flat(aligned.XLine2Point);
                            _drawingDims.Add((id, new DimSpan(p, q, (q - p).Normalized(), Flat(aligned.DimLinePoint))));
                            break;
                    }
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Đọc dim của bản vẽ", ex); // không đọc được → vẽ dim như cũ
            }

            return _drawingDims;
        }

        private static Vector2 Flat(Autodesk.AutoCAD.Geometry.Point3d p) => new Vector2(p.X, p.Y);

        /// <summary>Đối tượng mang thẻ bộ <paramref name="deployId"/> — chọn cả bản vẽ theo tên app XData (một lần cho cả lệnh); không chọn được (ngoài lệnh, bản vẽ khác) → rỗng.</summary>
        private IReadOnlyList<ObjectId> TaggedItems(string deployId)
        {
            if (_taggedByDeploy is null)
            {
                _taggedByDeploy = new Dictionary<string, List<ObjectId>>(StringComparer.Ordinal);
                try
                {
                    Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                    if (doc != null && doc.Database == _db)
                    {
                        var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.ExtendedDataRegAppName, DeployTag.App) });
                        PromptSelectionResult found = doc.Editor.SelectAll(filter);
                        if (found.Status == PromptStatus.OK)
                        {
                            foreach (ObjectId id in found.Value.GetObjectIds())
                            {
                                if (_tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity && DeployRepresentation.Read(entity) is DeployTag tag && tag.DeployId.Length > 0)
                                {
                                    if (!_taggedByDeploy.TryGetValue(tag.DeployId, out List<ObjectId>? list))
                                    {
                                        _taggedByDeploy[tag.DeployId] = list = new List<ObjectId>();
                                    }

                                    list.Add(id);
                                }
                            }
                        }
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    ProjectRuntime.Logger?.Error("Dò bản trùng của bộ triển khai", ex); // không dọn được thì thôi — không làm hỏng lần vẽ
                }
            }

            return _taggedByDeploy.TryGetValue(deployId, out List<ObjectId>? items) ? items : (IReadOnlyList<ObjectId>)Array.Empty<ObjectId>();
        }
    }
}
