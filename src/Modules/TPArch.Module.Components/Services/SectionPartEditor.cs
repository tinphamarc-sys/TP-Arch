using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Sections;
using TPArch.Core.Geometry;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using SectionType = TPArch.Core.Sections.SectionType;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Áp thay đổi trên bảng nhỏ cho các cấu kiện đang chọn (spec docs/specs/ui/draw-any-view.md mục 4, 9, 12). Tường đang có cửa: đổi cả cột tường rồi hở lại đúng các cửa; cửa, hốc: tường liền ở hình cũ, hở
    /// theo hình mới; trần: ty treo theo sàn đang có phía trên. Một phiên bản dùng cho một transaction ghi.
    /// </summary>
    internal sealed class SectionPartEditor
    {
        private readonly Transaction _tr;
        private readonly SectionWriter _writer;
        private readonly IReadOnlyList<SectionPartPatch> _patches;
        private readonly Dictionary<string, IReadOnlyList<SectionType>> _types = new Dictionary<string, IReadOnlyList<SectionType>>(StringComparer.Ordinal);
        private SectionSceneReader? _around;

        public SectionPartEditor(Transaction tr, SectionWriter writer, IReadOnlyList<SectionPartPatch> patches)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _writer = writer ?? throw new ArgumentNullException(nameof(writer));
            _patches = patches ?? throw new ArgumentNullException(nameof(patches));
        }

        /// <summary>Số món chưa có sàn, dầm để chạm.</summary>
        public int Loose { get; private set; }

        /// <summary>Đang sửa toàn trần.</summary>
        public bool IsCeilings { get; private set; }

        /// <param name="spaceId">Nơi vẽ tường phải dựng lại từ đầu.</param>
        public void Run(IEnumerable<ObjectId> ids, ObjectId spaceId)
        {
            var items = new List<(Polyline Carrier, SectionPart Part)>();
            foreach (ObjectId id in ids)
            {
                if (_tr.GetObject(id, OpenMode.ForWrite, false, true) is Polyline carrier && SectionEntities.Read(_tr, carrier) is SectionPart part)
                {
                    SectionEntities.TrimMissing(_tr, carrier, part);
                    items.Add((carrier, part));
                    if (!_types.ContainsKey(part.Kind))
                    {
                        _types[part.Kind] = SectionTypeSource.Of(part.Kind);
                    }
                }
            }

            bool delete = _patches.Any(p => p.Delete);
            IsCeilings = items.Count > 0 && items.All(i => i.Part.IsCeiling);
            if (items.Any(i => i.Part.IsHole || IsCutWall(i.Part) || (i.Part.IsCeiling && !delete)) || (!delete && _patches.Any(p => p.Touch)))
            {
                _around = _writer.ReadAround(items.SelectMany(i => PolylineShapes.Vertices(i.Carrier)));
            }

            if (delete)
            {
                Delete(items, spaceId);
            }
            else
            {
                Edit(items, spaceId);
            }
        }

        private static bool IsCutWall(SectionPart part) => part.IsWall && part.IsCut;

        /// <summary>Xóa cửa thì tường liền lại; xóa cả tường lẫn cửa thì không dựng lại tường.</summary>
        private void Delete(List<(Polyline Carrier, SectionPart Part)> items, ObjectId spaceId)
        {
            if (_around != null)
            {
                SectionWallSet walls = _around.Scene.Walls;
                bool others = items.Any(i => !i.Part.IsHole);
                foreach ((Polyline carrier, SectionPart _) in items.Where(i => !i.Part.IsHole))
                {
                    walls.Remove(_around.KeyOf(carrier.ObjectId));
                }

                foreach ((Polyline carrier, SectionPart _) in items.Where(i => i.Part.IsHole))
                {
                    int key = _around.KeyOf(carrier.ObjectId);
                    if (walls.Holes.TryGetValue(key, out (SectionPart Part, List<Vector2> Outline) hole))
                    {
                        if (others && hole.Part.Hole?.Bed is SectionBed bed)
                        {
                            bed.Wall = null;
                        }

                        walls.Heal(key, hole.Part, hole.Outline);
                    }
                }

                _writer.Rebuild(walls, _around.IdOf, spaceId);
            }

            foreach ((Polyline carrier, SectionPart _) in items)
            {
                _writer.Erase(carrier);
            }
        }

        private void Edit(List<(Polyline Carrier, SectionPart Part)> items, ObjectId spaceId)
        {
            SectionWallSet? walls = _around?.Scene.Walls;
            var holes = new Dictionary<int, SectionHoleChange>();
            foreach ((Polyline carrier, SectionPart part) in items.Where(i => !i.Part.IsHole))
            {
                int key = _around?.KeyOf(carrier.ObjectId) ?? 0;
                if (walls != null && walls.IsWall(key))
                {
                    foreach (SectionHoleChange change in walls.EditWall(key, (whole, ring) => Change(whole, ring)))
                    {
                        holes[change.Key] = change;
                    }

                    continue;
                }

                _around?.Remove(carrier.ObjectId); // không tự chạm chính nó
                List<Vector2>? now = PolylineShapes.Vertices(carrier);
                bool curved = PolylineShapes.HasArc(carrier), remake = part.IsCeiling && _patches.Any(p => p.TypeId != null) && (curved || SectionCeilings.IsFree(part, now));
                now = curved && !remake ? null : now;
                if (part.IsCeiling && now != null)
                {
                    SectionCeilingPlacer.Measure(part, now, _around!.Scene); // người dùng có thể vừa dời sàn: tính từ cao thật
                }

                (SectionPart after, List<Vector2>? outline) = Change(part, now, remake: remake);
                if (after.IsCeiling && outline != null)
                {
                    SectionCeilingPlacer.Measure(after, outline, _around!.Scene);
                }

                _writer.Apply(carrier, part, after, outline);
                _around?.Put(_tr, carrier.ObjectId);
            }

            var moves = new List<SectionHoleMove>();
            foreach ((Polyline carrier, SectionPart part) in items.Where(i => i.Part.IsHole))
            {
                int key = _around!.KeyOf(carrier.ObjectId);
                if (walls!.Holes.TryGetValue(key, out (SectionPart Part, List<Vector2> Outline) hole))
                {
                    moves.Add(Move(key, hole.Part.Clone(), hole.Outline));
                }
                else
                {
                    _writer.Apply(carrier, part, Change(part, null, SectionFrame.Of(PolylineShapes.Vertices(carrier))?.FacesRight != false).Part, null); // hình có cung: chỉ đổi dữ liệu
                }
            }

            if (walls is null)
            {
                return;
            }

            foreach (SectionHoleChange change in walls.Move(moves))
            {
                holes[change.Key] = change;
            }

            _writer.Rebuild(walls, _around!.IdOf, spaceId, holes.Values);
        }

        /// <summary>Mọi thay đổi trên một món; <paramref name="outline"/> null = hình có cung, chỉ đổi dữ liệu.</summary>
        /// <param name="remake">Trần người dùng đã sửa thành hình tự do: bấm ô hình là dựng lại hình đó tại chỗ.</param>
        private (SectionPart Part, List<Vector2>? Outline) Change(SectionPart part, List<Vector2>? outline, bool mouthLeft = true, bool remake = false)
        {
            foreach (SectionPartPatch patch in _patches)
            {
                SectionPart next = part.Clone();
                if (remake && patch.TypeId != null)
                {
                    remake = false;
                    if (SectionCeilingPlacer.Remake(part, SectionType.Find(_types[part.Kind], patch.TypeId)?.Template, patch.TypeId, outline!, _around!.Scene) is (SectionPart made, List<Vector2> ring))
                    {
                        (next, outline) = (made, ring);
                    }
                }
                else if (!patch.Touch)
                {
                    SectionPartEdits.Apply(next, patch, _types[part.Kind], mouthLeft);
                    if (patch.TypeId != null && part.IsCeiling && outline != null)
                    {
                        SectionCeilingPlacer.KeepUnder(next, part.Ceiling, outline, _around!.Scene);
                    }

                    outline = outline is null ? null : SectionPartEdits.Outline(part, next, outline) ?? outline;
                }
                else if (outline != null && Touch(part, outline) is (SectionPart fitted, List<Vector2> touched))
                {
                    (next, outline) = (fitted, touched);
                }
                else
                {
                    Loose++;
                }

                part = next;
            }

            return (part, outline);
        }

        /// <summary>Tự chạm lại: tường, cột theo sàn dưới – dầm / sàn trên; trần khít hai mặt tường, cao theo sàn trên. Không có gì để chạm → null.</summary>
        private (SectionPart Part, List<Vector2> Outline)? Touch(SectionPart part, List<Vector2> outline)
        {
            SectionScene scene = _around!.Scene;
            if (part.IsCeiling)
            {
                double height = SettingsRules.WallHeight(ComponentsRuntime.CurrentSettings());
                return SectionCeilingPlacer.Refit(part, outline, scene, height, elevation: false) ?? SectionCeilingPlacer.Refit(part, outline, scene, height, elevation: true);
            }

            if (!(SectionPlacer.Retouch(part, outline, scene) is SectionDraft draft))
            {
                return null;
            }

            SectionPart next = part.Clone();
            next.Height = draft.Outline.Max(p => p.Y) - draft.Outline.Min(p => p.Y);
            return (next, draft.Outline);
        }

        private SectionHoleMove Move(int key, SectionPart before, List<Vector2> from)
        {
            before.Hole!.Sill = SectionPlacer.SillOf(before, from, _around!.Scene) ?? before.Hole.Sill; // người dùng có thể vừa dời sàn: tính từ cao đáy thật
            SectionPart part = before;
            List<Vector2> outline = from;
            bool flip = false, mouthLeft = SectionFrame.Of(from)?.FacesRight != false;
            foreach (SectionPartPatch patch in _patches.Where(p => !p.Touch))
            {
                SectionPart next = part.Clone();
                SectionPartEdits.Apply(next, patch, _types[part.Kind], mouthLeft);
                outline = SectionPartEdits.Outline(part, next, outline, patch.Flip) ?? outline;
                flip |= patch.Flip;
                mouthLeft ^= patch.Flip;
                part = next;
            }

            return new SectionHoleMove(key, part, outline, before, from) { Adapt = flip && part.IsNiche ? true : (bool?)null }; // hốc đổi phía: miệng áp mặt tường bên kia
        }
    }
}
