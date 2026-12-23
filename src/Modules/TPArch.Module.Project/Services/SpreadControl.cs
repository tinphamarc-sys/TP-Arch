using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.UI.QuickPanel;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Phần chung của nút "Áp cho N … khác" ở các mini panel ký hiệu (23/12 — bỏ nút gạt Đồng bộ | Riêng): lệnh sửa vừa đổi MỘT món thì ghi lại thông số đã đổi
    /// (<see cref="Remember"/>), đếm các món khác rồi mời (<see cref="Offer"/>); người dùng bấm → đúng các thông số đó gửi lại lệnh với dấu lan. Đổi tiếp trên cùng món → gộp; đổi sang
    /// nhóm thông số khác hoặc chọn món khác → bỏ lời mời cũ. Rê chuột lên nút → khung các món sắp đổi hiện vàng (hình tạm, rời nút là mất).
    /// </summary>
    internal sealed class SpreadControl<T> : IDisposable
        where T : class
    {
        private const short GlowColor = 2; // vàng — như nút phạm vi của Đặt đồ
        private const int GlowLimit = 200;

        private readonly SpreadOffer _offer;
        private readonly Action<IReadOnlyList<T>> _send;
        private readonly TransientPreview _glow = new TransientPreview();
        private readonly List<T> _patches = new List<T>();
        private IReadOnlyList<long> _targets = Array.Empty<long>();
        private Document? _doc;
        private string _key = string.Empty;
        private string _group = string.Empty;

        public SpreadControl(SpreadOffer offer, Action<IReadOnlyList<T>> send)
        {
            _offer = offer;
            _send = send;
            _offer.Requested += OnRequested;
            _offer.Hover += OnHover;
        }

        /// <summary>Panel đang hiện món <paramref name="key"/>: món khác món vừa sửa → thôi mời.</summary>
        public void Follow(Document doc, string key)
        {
            if (!ReferenceEquals(doc, _doc) || !string.Equals(key, _key, StringComparison.Ordinal))
            {
                Clear();
            }
        }

        /// <summary>Ghi các thay đổi vừa áp cho món <paramref name="key"/>; trả mọi thay đổi cùng nhóm tính từ lúc chọn món (lần sau đè lần trước khi áp theo thứ tự).</summary>
        public IReadOnlyList<T> Remember(Document doc, string key, string group, IEnumerable<T> patches)
        {
            if (!ReferenceEquals(doc, _doc) || !string.Equals(key, _key, StringComparison.Ordinal) || !string.Equals(group, _group, StringComparison.Ordinal))
            {
                Clear();
                _doc = doc;
                _key = key;
                _group = group;
            }

            _patches.AddRange(patches);
            return _patches;
        }

        /// <summary>Mời áp các thay đổi đã ghi; <paramref name="label"/> rỗng = không còn món nào khác → ẩn nút.</summary>
        public void Offer(string? label, IReadOnlyList<long> targets, string? tip = null)
        {
            _glow.Clear();
            _targets = targets;
            _offer.Show(label, tip);
        }

        public void Clear()
        {
            _patches.Clear();
            _targets = Array.Empty<long>();
            _doc = null;
            _key = string.Empty;
            _group = string.Empty;
            _glow.Clear();
            _offer.Clear();
        }

        public void Dispose()
        {
            _offer.Requested -= OnRequested;
            _offer.Hover -= OnHover;
            _glow.Dispose();
        }

        private void OnRequested(object? sender, EventArgs e)
        {
            List<T> patches = _patches.ToList();
            Clear();
            if (patches.Count > 0)
            {
                _send(patches);
            }
        }

        private void OnHover(object? sender, bool over)
        {
            _glow.Clear();
            if (!over || !(_doc is Document doc) || _targets.Count == 0 || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            try
            {
                IReadOnlyList<long> targets = _targets;
                List<Extents3d> boxes = doc.ReadOnly(tr =>
                {
                    var found = new List<Extents3d>();
                    foreach (long handle in targets.Take(GlowLimit))
                    {
                        if (doc.Database.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                        {
                            try
                            {
                                found.Add(entity.GeometricExtents);
                            }
                            catch (Autodesk.AutoCAD.Runtime.Exception)
                            {
                                // Không có khung bao (chữ trống…): bỏ qua.
                            }
                        }
                    }

                    return found;
                });
                foreach (Extents3d box in boxes)
                {
                    _glow.Add(EntityFactory.CreatePolyline(new[]
                    {
                        new Vector2(box.MinPoint.X, box.MinPoint.Y),
                        new Vector2(box.MaxPoint.X, box.MinPoint.Y),
                        new Vector2(box.MaxPoint.X, box.MaxPoint.Y),
                        new Vector2(box.MinPoint.X, box.MaxPoint.Y),
                    }, true), GlowColor);
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Warn("Không tô được các ký hiệu sắp đổi: " + ex.Message);
            }
        }
    }
}
