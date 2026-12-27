using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Vùng gộp của tường nét rời (ADR-0021): polyline biên / lỗ, hatch liên kết, nét trát. Vẽ lại = DÙNG LẠI nét đang có (AGENTS mục 29, 33, 37): vùng không đổi thì không đụng; vùng đổi thì
    /// sửa ngay trên polyline / hatch cũ (Core <see cref="WallRegionReuse"/>) nên layer, màu, kiểu nét, mẫu hatch người dùng tự đổi, dim bám góc tường, GROUP không mất. Thứ người dùng
    /// tách riêng ra (hatch dời / chép riêng, mảnh do EXPLODE) thành nét của người dùng, tool không xóa.
    /// </summary>
    internal sealed partial class WallRenderer
    {
        private static readonly Autodesk.AutoCAD.Runtime.RXClass CurveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
        private static readonly Autodesk.AutoCAD.Runtime.RXClass HatchClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Hatch));
        private static readonly Autodesk.AutoCAD.Runtime.RXClass ReferenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));

        /// <summary>Đối tượng vùng vừa vẽ trong lần dựng tầng này — đưa xuống DƯỚI CÙNG (<see cref="SendBack"/>).</summary>
        private readonly List<ObjectId> _newCore = new List<ObjectId>();

        private readonly List<ObjectId> _newFinish = new List<ObjectId>();

        private readonly List<ObjectId> _newHatch = new List<ObjectId>();

        /// <summary>Nét trát người dùng kéo lệch hình tool tính chưa tới mức này (mm — bằng mũi nhọn dài nhất của lớp trát 15 mm) → giữ nét người dùng.</summary>
        private const double DragSlack = 60;

        /// <summary>
        /// Nét trát (handle biên ngoài) người dùng vừa kéo CÙNG thân tường mà tường thành hình tự do (kéo xiên má cửa, một góc): bề dày trát ở đó không còn đều, vẽ lại đúng 15 mm là làm lệch
        /// nét người dùng.
        /// </summary>
        public HashSet<long> Dragged { get; } = new HashSet<long>();

        /// <summary>
        /// Vùng (handle biên ngoài) mà lượt này đã đọc nét người dùng sửa thành tường: chỗ nét còn khác hình tường là do luật nối tường / cửa → vẽ theo tường. Nét vùng khác lệch hình tool vẽ
        /// = sửa tay, giữ (<see cref="WallHandEdits"/>).
        /// </summary>
        public HashSet<long> Read { get; } = new HashSet<long>();

        private void RebuildRegions(ObjectId spaceId, string level)
        {
            if (spaceId.IsErased)
            {
                return;
            }

            var space = (BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForRead);
            var walls = new List<(ObjectId Id, Wall Wall)>();
            var oldBlocks = new List<(ObjectId Id, Wall Wall)>();
            var stale = new List<ObjectId>();
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !(id.ObjectClass.IsDerivedFrom(CurveClass) || id.ObjectClass.IsDerivedFrom(HatchClass) || id.ObjectClass.IsDerivedFrom(ReferenceClass)))
                {
                    continue;
                }

                DBObject obj = _tr.GetObject(id, OpenMode.ForRead);
                if (WallEntities.RegionTag(obj) is { } tag)
                {
                    if (tag.Level == level)
                    {
                        stale.Add(id);
                    }

                    continue;
                }

                try
                {
                    if (WallEntities.TryRead(_tr, obj, out Wall wall) && (wall.LevelId ?? string.Empty) == level)
                    {
                        (obj is BlockReference ? oldBlocks : walls).Add((id, wall));
                        if (obj is Polyline carrier && carrier.Visible)
                        {
                            _tr.ForWriting(carrier).Visible = false; // Bản vẽ cũ (nét tim còn hiện, kể cả khi bật layer A_Wall_Center) → ẩn hẳn (02/12).
                        }
                    }
                }
                catch (System.IO.InvalidDataException)
                {
                    // Tường hỏng dữ liệu: bỏ qua (không gộp).
                }
            }

            // Tường block cũ cùng tầng → nét tim (một lần) để vùng gộp gồm đủ tường.
            foreach ((ObjectId id, Wall wall) in oldBlocks)
            {
                ObjectId carrier = Replace((Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true), wall);
                walls.Add((carrier, wall));
            }

            // Chỉ vẽ lại vùng ĐỔI (người dùng 01/12: "tường nào vẽ lại / cập nhật mới tác động, còn tường không ảnh hưởng giữ nguyên"; mục 33).
            OldObjects old = Collect(stale, spaceId, level);
            _newCore.Clear();
            _newFinish.Clear();
            _newHatch.Clear();
            if (!space.IsWriteEnabled)
            {
                space.UpgradeOpen();
            }

            var pieces = new List<WallRegionPiece>();
            var sample = new Dictionary<string, Wall>(StringComparer.Ordinal);
            var computed = new List<(Wall Wall, WallShape Shape)>();
            List<IReadOnlyList<Vector2>> freeOutlines = walls.Where(w => w.Wall.IsFree).Select(w => (IReadOnlyList<Vector2>)WallFree.Points(w.Wall)).ToList();
            foreach ((ObjectId carrierId, Wall wall) in walls)
            {
                WallShape shape;
                try
                {
                    shape = _shapes.TryGetValue(carrierId.Handle.Value, out WallShape? cached) ? cached : Compute(wall, spaceId);
                }
                catch (ArgumentException ex)
                {
                    Warnings.Add($"Tường {wall.Name}: {ex.Message}");
                    continue;
                }

                if (!wall.IsFree && freeOutlines.Count > 0)
                {
                    WallFreeCut.Apply(shape, freeOutlines); // dừng ở mặt tường tự do (không nối góc)
                }

                WallRegionPiece piece = WallRegions.PieceOf(wall, shape);
                pieces.Add(piece);
                if (!sample.ContainsKey(piece.Key))
                {
                    sample[piece.Key] = wall;
                }

                computed.Add((wall, shape));
                if (shape.FinishRegionsUnsupported)
                {
                    DrawFinishes(space, wall, shape, level, old); // bo góc đặc có trát: nét trát rời như trước
                }
            }

            // Lớp trát = một nét liền theo mặt ngoài vữa (người dùng 02/12): vỏ trát − lõi − cột, bỏ cạnh trùng lõi.
            IEnumerable<IReadOnlyList<Vector2>> columns = ColumnsIn(spaceId).Where(c => WallColumnCut.SameLevel(level, c.LevelId)).Select(c => c.Outline);
            var fallback = new HashSet<string>(StringComparer.Ordinal);
            List<WallRegion> finishes = WallRegions.BuildFinishes(computed, columns, fallback);
            if (fallback.Count > 0)
            {
                // Phép trừ đa giác không dựng trọn (hình lạ) → nét trát rời như trước cho các tường đó, không vẽ vùng sai.
                foreach ((Wall wall, WallShape shape) in computed.Where(c => fallback.Contains(c.Wall.Id) && !c.Shape.FinishRegionsUnsupported))
                {
                    DrawFinishes(space, wall, shape, level, old);
                }

                Warnings.Add($"Lớp trát tầng {level}: chưa dựng được vùng kín cho {fallback.Count} tường — vẽ nét trát rời.");
            }

            List<WantedRegion> wanted = finishes
                .Select(region => new WantedRegion(region, Layer(WallRegions.FinishTypeOf(region.Key) == FinishType.Outer ? LayerIds.FinishOuter : LayerIds.FinishInner), null, null))
                .ToList();
            foreach (WallRegion region in WallRegions.Build(pieces))
            {
                if (sample.TryGetValue(region.Key, out Wall? wall))
                {
                    wanted.Add(new WantedRegion(region, Layer(LayerIds.WallEdgeFor(_settings, wall.MaterialId)), wall, ExpectedHatch(wall, level)));
                }
            }

            Redraw(space, wanted.Where(w => !TryKeep(old, w, level)).ToList(), old, level);
            Sweep(old);
            SendBack(space);
            _dirty.Remove((spaceId, level)); // tường cũ vừa chuyển đã đánh dấu lại tầng này — đã dựng xong
        }

        /// <summary>
        /// Tường vẽ ra mặc định DRAWORDER = Back (người dùng chốt 01/12): vùng vừa vẽ xuống dưới mọi đối tượng khác của không gian (cửa, đồ, cột, chữ nằm trên); trong tường:
        /// hatch dưới cùng → lớp trát → biên lõi (nét lõi nằm trên chỗ trùng, như W5b). Nét dùng lại giữ thứ tự đang có.
        /// </summary>
        private void SendBack(BlockTableRecord space)
        {
            if (_newCore.Count + _newFinish.Count + _newHatch.Count == 0)
            {
                return;
            }

            var order = (DrawOrderTable)_tr.GetObject(space.DrawOrderTableId, OpenMode.ForWrite);
            foreach (List<ObjectId> ids in new[] { _newCore, _newFinish, _newHatch })
            {
                ObjectId[] live = ids.Where(i => !i.IsErased).ToArray();
                if (live.Length > 0)
                {
                    order.MoveToBottom(new ObjectIdCollection(live)); // lần sau xuống dưới lần trước → hatch dưới cùng
                }
            }
        }

        // ---------- Đang có trên bản vẽ ----------

        /// <summary>Một polyline vòng vùng đang có.</summary>
        private sealed class OldLine
        {
            public OldLine(Polyline line, RegionDrawn? drawn, bool copy)
            {
                Id = line.ObjectId;
                Handle = line.Handle.Value;
                Drawn = drawn;
                Copy = copy;
                Used = line.IsErased;
                Vertices = WallEntities.CarrierVertices(line, out bool closed) ?? new List<BulgePoint>();
                Closed = closed;
            }

            public ObjectId Id { get; }

            public long Handle { get; }

            public RegionDrawn? Drawn { get; }

            /// <summary>Bản COPY của người dùng (handle trong thẻ khác handle thật).</summary>
            public bool Copy { get; }

            /// <summary>Đỉnh hiện tại; rỗng = không nằm trên mặt bằng (không dùng lại).</summary>
            public List<BulgePoint> Vertices { get; }

            public bool Closed { get; }

            public bool Used { get; set; }
        }

        private sealed class OldHatch
        {
            public OldHatch(Hatch hatch, RegionDrawn? drawn)
            {
                Id = hatch.ObjectId;
                Drawn = drawn;
                Copy = drawn != null && drawn.Self != hatch.Handle.Value;
                Bounds = new HashSet<ObjectId>(hatch.GetAssociatedObjectIds().Cast<ObjectId>().Where(i => !i.IsNull && !i.IsErased));
            }

            public ObjectId Id { get; }

            public RegionDrawn? Drawn { get; }

            public bool Copy { get; }

            /// <summary>Các polyline hatch đang liên kết.</summary>
            public HashSet<ObjectId> Bounds { get; }

            public bool Used { get; set; }
        }

        /// <summary>Một vùng gộp đang có trên bản vẽ: các vòng (số thứ tự → polyline), hatch, dữ liệu vùng trên biên ngoài.</summary>
        private sealed class OldRegion
        {
            public Dictionary<int, OldLine> Loops { get; } = new Dictionary<int, OldLine>();

            public OldHatch? Hatch { get; set; }

            /// <summary>Hatch vừa mất vì người dùng xóa TƯỜNG (bấm trúng hatch, quét cả vùng): phần tường còn lại vẫn tô, tô như cái đã mất.</summary>
            public OldHatch? GoneHatch { get; set; }

            public WallRegionData? Data { get; set; }

            /// <summary>Hai polyline cùng nhận là một vòng, hai hatch cùng một biên → vẽ lại.</summary>
            public bool Broken { get; set; }

            public bool Used { get; set; }

            /// <summary>Người dùng vừa xóa nét vùng này: không dùng lại nét được, chỉ lấy màu / layer cho phần tường còn lại.</summary>
            public bool Ghost { get; set; }

            /// <summary>Nét trong vừa về lại mang thẻ của vùng khác (vùng đã vẽ lại từ lúc xóa) → phải ghi lại thẻ.</summary>
            public bool Retag { get; set; }

            /// <summary>Hatch đang tô riêng, không liên kết (<see cref="FillOpened"/>): nét biên đủ lại thì phải nối lại.</summary>
            public bool Loose => Hatch != null && Loops.TryGetValue(0, out OldLine? outer) && outer.Drawn?.Loose == true;

            /// <summary>Tool đã vẽ hatch cho vùng này mà giờ không còn: người dùng xóa → để trống.</summary>
            public bool Unhatched => !Ghost && Hatch is null && GoneHatch is null && Loops.TryGetValue(0, out OldLine? outer) && outer.Drawn?.Hatched == true;
        }

        private sealed class OldObjects
        {
            /// <summary>Handle biên ngoài → vùng.</summary>
            public Dictionary<long, OldRegion> Regions { get; } = new Dictionary<long, OldRegion>();

            public List<OldLine> Lines { get; } = new List<OldLine>();

            public List<OldHatch> Hatches { get; } = new List<OldHatch>();

            /// <summary>Nét trát rời theo mã tường.</summary>
            public List<(ObjectId Id, string WallId, RegionDrawn? Drawn)> Finishes { get; } = new List<(ObjectId, string, RegionDrawn?)>();

            /// <summary>Mảnh vỡ của nét / hatch vùng (EXPLODE chép cả thẻ sang mảnh) → nét của người dùng.</summary>
            public List<ObjectId> Pieces { get; } = new List<ObjectId>();

            /// <summary>Nét vùng kiểu cũ không đọc được → xóa, vẽ lại.</summary>
            public List<ObjectId> Unknown { get; } = new List<ObjectId>();
        }

        /// <summary>Đọc mọi đối tượng vùng của tầng: vùng theo handle biên ngoài (thẻ vòng W4), hatch theo liên kết — mất liên kết thì theo handle biên ghi lúc vẽ.</summary>
        private OldObjects Collect(List<ObjectId> stale, ObjectId spaceId, string level)
        {
            var old = new OldObjects();
            var ghosts = Erased.Select(h => _db.TryGetObjectId(new Handle(h), out ObjectId id) ? id : ObjectId.Null).Where(id => !id.IsNull && id.IsErased
                && _tr.GetObject(id, OpenMode.ForRead, true) is Polyline line && line.OwnerId == spaceId && WallEntities.RegionLoopTag(line) != null && WallEntities.RegionTag(line)?.Level == level)
                .OrderBy(id => WallEntities.RegionLoopTag(_tr.GetObject(id, OpenMode.ForRead, true))?.Index); // nét ngoài trước
            var back = new List<(OldLine Line, OldRegion Region, int Index)>(); // nét trong OOPS vừa đưa lại
            foreach (ObjectId id in stale.Concat(ghosts).ToList())
            {
                DBObject obj = _tr.GetObject(id, OpenMode.ForRead, true);
                RegionDrawn? drawn = WallEntities.Drawn(obj);
                (string _, string _, string role, string wallId) = WallEntities.RegionTag(obj)!.Value;
                if (role == WallEntities.RoleFinish)
                {
                    old.Finishes.Add((id, wallId, drawn));
                }
                else if (obj is Hatch hatch)
                {
                    old.Hatches.Add(new OldHatch(hatch, drawn));
                }
                else if (role == WallEntities.RoleHatch || !(obj is Polyline polyline))
                {
                    old.Pieces.Add(id);
                }
                else if (WallEntities.RegionLoopTag(obj) is { } loop && loop.Index >= 0)
                {
                    if (obj.IsErased && loop.Index > 0 && !(old.Regions.TryGetValue(loop.Outer, out OldRegion? around) && around.Ghost))
                    {
                        continue; // xóa riêng nét trong: vùng vẫn còn nét ngoài (HandEdited giữ nguyên)
                    }

                    var line = new OldLine(polyline, drawn, loop.Self != obj.Handle.Value);
                    old.Lines.Add(line);
                    if (line.Copy)
                    {
                        continue;
                    }

                    if (!old.Regions.TryGetValue(loop.Outer, out OldRegion? region))
                    {
                        old.Regions[loop.Outer] = region = new OldRegion();
                    }

                    if (loop.Index > 0 && !obj.IsErased && EditSync.WasRestored(_db, line.Handle))
                    {
                        back.Add((line, region, loop.Index));
                        continue;
                    }

                    region.Broken |= region.Loops.ContainsKey(loop.Index);
                    region.Ghost |= obj.IsErased;

                    region.Loops[loop.Index] = line;
                    if (loop.Index == 0)
                    {
                        region.Data = WallEntities.ReadRegion(_tr, obj);
                    }
                }
                else
                {
                    old.Unknown.Add(id);
                }
            }

            foreach ((OldLine line, OldRegion region, int index) in back)
            {
                // Từ lúc xóa vùng có thể đã vẽ lại (thêm cửa chỗ khác): nét về nhận đúng chỗ đang trống có hình của nó; không có → theo thẻ; chỗ đó tool đã vẽ nét khác → bỏ.
                (OldRegion Region, int Index) home = old.Regions.Values.Where(r => !r.Ghost && r.Data != null)
                    .SelectMany(r => Enumerable.Range(0, r.Data!.Loops.Count).Where(i => i > 0 && !r.Loops.ContainsKey(i)).Select(i => (Region: r, Index: i)))
                    .FirstOrDefault(m => WallRegionReuse.Fit(m.Region.Data!.Loops[m.Index].ToLoop(), line.Vertices, line.Closed, out bool _) != null);
                if (home.Region != null)
                {
                    home.Region.Loops[home.Index] = line;
                    home.Region.Retag |= home.Region != region || home.Index != index;
                }
                else if (!region.Loops.ContainsKey(index))
                {
                    region.Loops[index] = line;
                }
            }

            Dictionary<ObjectId, OldRegion> byLine = old.Regions.Values.SelectMany(r => r.Loops.Values.Select(l => (l.Id, Region: r))).GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First().Region);
            OldRegion? Around(OldHatch hatch) => hatch.Bounds.Select(b => byLine.TryGetValue(b, out OldRegion? region) ? region : null).FirstOrDefault(r => r != null);
            foreach (OldHatch hatch in old.Hatches)
            {
                OldRegion? owner = Around(hatch);
                if (owner is null && !hatch.Copy && hatch.Bounds.Count == 0 && hatch.Drawn != null && !hatch.Drawn.MovedBox(Box(hatch.Id)))
                {
                    old.Regions.TryGetValue(hatch.Drawn.Outer, out owner); // người dùng gỡ liên kết hatch: vẫn là hatch của vùng đó
                }

                if (owner != null)
                {
                    owner.Broken |= owner.Hatch != null;
                    owner.Hatch = hatch;
                }
            }

            foreach (long handle in Erased)
            {
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && id.IsErased && _tr.GetObject(id, OpenMode.ForRead, true) is Hatch lost && lost.OwnerId == spaceId
                    && WallEntities.RegionTag(lost)?.Level == level)
                {
                    var gone = new OldHatch(lost, WallEntities.Drawn(lost));
                    OldRegion? owner = Around(gone);
                    if (owner != null || (gone.Drawn != null && old.Regions.TryGetValue(gone.Drawn.Outer, out owner)))
                    {
                        owner.GoneHatch = gone;
                    }
                }
            }

            LostHatches.AddRange(old.Regions.Where(r => r.Value.Ghost && r.Value.Hatch != null).Select(r => (r.Value.Hatch!.Id, r.Key)));
            return old;
        }

        // ---------- Cần có ----------

        /// <summary>Vùng phải có trên bản vẽ sau lần dựng này.</summary>
        private sealed class WantedRegion
        {
            public WantedRegion(WallRegion region, ObjectId layerId, Wall? wall, (string Pattern, double Scale, double Angle)? hatch)
            {
                Region = region;
                LayerId = layerId;
                Wall = wall;
                Hatch = hatch;
                Lines = new OldLine?[region.Loops.Count];
                Before = new WallRegionLoop?[region.Loops.Count];
                Reshape = new bool[region.Loops.Count];
                Shape = new HandDrawn?[region.Loops.Count];
                Absent = new bool[region.Loops.Count];
            }

            /// <summary>Vòng có thể xoay đỉnh đầu theo nét dùng lại (<see cref="WallRegionReuse"/>).</summary>
            public WallRegion Region { get; set; }

            public ObjectId LayerId { get; }

            /// <summary>Tường mẫu của vùng lõi (vật liệu, hatch); null = lớp trát.</summary>
            public Wall? Wall { get; }

            public (string Pattern, double Scale, double Angle)? Hatch { get; }

            /// <summary>Nét đang có dùng lại cho từng vòng (null = vẽ nét mới).</summary>
            public OldLine?[] Lines { get; }

            /// <summary>Vòng tool đã vẽ cho nét dùng lại (null = nét đi ngược chiều / không rõ) — để biết góc nào còn đúng số thứ tự.</summary>
            public WallRegionLoop?[] Before { get; }

            /// <summary>Nét dùng lại phải sửa hình.</summary>
            public bool[] Reshape { get; }

            /// <summary>Hình phải vẽ cho vòng có khúc người dùng sửa tay (null = đúng như <see cref="Region"/>).</summary>
            public HandDrawn?[] Shape { get; }

            /// <summary>Nét trong người dùng đã xóa riêng: để trống.</summary>
            public bool[] Absent { get; }

            /// <summary>Vùng cũ mà vùng này nối tiếp (dùng lại nét, hoặc tách ra từ đó).</summary>
            public OldRegion? From { get; set; }
        }

        /// <summary>Hatch tường sẽ vẽ cho vùng của <paramref name="wall"/> (mẫu, tỷ lệ, góc); null = không hatch.</summary>
        private (string Pattern, double Scale, double Angle)? ExpectedHatch(Wall wall, string level)
        {
            MaterialDefinition? material = wall.Hatch ? _settings.FindMaterial(wall.MaterialId) : null;
            if (material is null || !material.HasHatch || !_hatchPatterns.Contains(material.Hatch))
            {
                return null;
            }

            // Tỉ lệ tự tính theo mật độ trên giấy + tỷ lệ của TẦNG (ADR-0018, B6c2), không dùng số cố định.
            double scale = HatchPatternCatalog.ScaleFor(_db, material.Hatch, material.HatchSpacing, _scales.Scale(_settings, level), material.HatchScale);
            return (material.Hatch, scale > 0 ? scale : 1, material.HatchAngleRadians);
        }

        /// <summary>Tường bật hatch mà không vẽ được hatch → cảnh báo (vật liệu chưa chọn mẫu hatch, vd. Tấm tường, Panel: không cảnh báo).</summary>
        private void WarnHatch(Wall wall)
        {
            if (!wall.Hatch)
            {
                return;
            }

            MaterialDefinition? material = _settings.FindMaterial(wall.MaterialId);
            if (material is null)
            {
                Warnings.Add($"Tường {wall.Name}: vật liệu không còn trong Cài đặt — vẽ không hatch.");
            }
            else if (material.HasHatch && !_hatchPatterns.Contains(material.Hatch))
            {
                Warnings.Add($"Tường {wall.Name}: không có mẫu hatch '{material.Hatch}' — vẽ không hatch.");
            }
        }

        /// <summary>
        /// Vùng trùng một vùng cũ chưa dùng (cùng dữ liệu vùng, mỗi vòng cùng đỉnh / cung, layer và hatch đúng như tool đặt hoặc như người dùng đã đổi) → không đụng tới.
        /// </summary>
        private bool TryKeep(OldObjects old, WantedRegion wanted, string level)
        {
            foreach (OldRegion region in old.Regions.Values)
            {
                if (region.Used || region.Broken || region.Ghost || region.Retag || region.GoneHatch != null || !(region.Data is WallRegionData data) || data.Key != wanted.Region.Key || data.Loops.Count != wanted.Region.Loops.Count
                    || region.Loops.Count > data.Loops.Count || data.WallIds.Count != wanted.Region.WallIds.Count || !data.WallIds.All(wanted.Region.WallIds.Contains))
                {
                    continue;
                }

                WallRegion aligned = WallRegionReuse.Align(wanted.Region, data.Loops.Select(l => l.ToLoop()).ToList());
                if (!string.Equals(JsonCodec.Serialize(WallRegionData.From(aligned, level)), JsonCodec.Serialize(data), StringComparison.Ordinal)
                    || !(HandEdited(region, data) || (!region.Loose && SameLoops(region, aligned, wanted.LayerId) && SameHatch(region, wanted.Hatch))))
                {
                    continue;
                }

                region.Used = true;
                foreach (OldLine line in region.Loops.Values)
                {
                    line.Used = true;
                }

                if (region.Hatch != null)
                {
                    region.Hatch.Used = true;
                }

                Note(region, wanted, level);
                return true;
            }

            return false;
        }

        /// <summary>Vùng vẽ trước 25/12 (thẻ chưa ghi tool vẽ ra sao) được giữ nguyên: ghi bù một lần — lần sau biết người dùng đổi gì.</summary>
        private void Note(OldRegion region, WantedRegion wanted, string level)
        {
            if (region.Loops.TryGetValue(0, out OldLine? outer) && outer.Drawn is null)
            {
                foreach (KeyValuePair<int, OldLine> loop in region.Loops)
                {
                    Tag((Entity)_tr.GetObject(loop.Value.Id, OpenMode.ForWrite, false, true), wanted, level, outer.Handle, loop.Key, region.Hatch != null);
                }
            }

            if (region.Hatch is OldHatch hatch && hatch.Drawn is null && outer != null)
            {
                TagHatch((Hatch)_tr.GetObject(hatch.Id, OpenMode.ForWrite, false, true), wanted.Region.Key, level, outer.Handle, null);
            }
        }

        /// <summary>
        /// Người dùng đã sửa hình nét này (khác lúc tool vẽ: kéo đỉnh, cắt hở, xóa riêng nét trong) mà tường của nó không đổi → GIỮ hình người dùng, không vẽ đè (02/12: "không được tự động
        /// undo của người dùng"; chỉ vẽ lại khi chính tường đó đổi).
        /// </summary>
        private bool HandEdited(OldRegion region, WallRegionData data)
        {
            if (OverwriteEdits)
            {
                return false;
            }

            for (int index = 0; index < data.Loops.Count; index++)
            {
                if (!region.Loops.TryGetValue(index, out OldLine? line))
                {
                    return index > 0; // nét trong bị xóa riêng
                }

                if (!(_tr.GetObject(line.Id, OpenMode.ForRead) is Polyline polyline))
                {
                    return false;
                }

                if (!polyline.Closed && !data.Loops[index].Open && polyline.StartPoint.DistanceTo(polyline.EndPoint) > WallRegionEdits.Tolerance)
                {
                    return true;
                }

                var vertices = new List<BulgePoint>();
                for (int i = 0; i < polyline.NumberOfVertices; i++)
                {
                    Point3d point = polyline.GetPoint3dAt(i);
                    vertices.Add(new BulgePoint(new Vector2(point.X, point.Y), polyline.GetBulgeAt(i)));
                }

                if (!WallRegionEdits.InterpretDrawn(data.Loops[index].ToLoop(), vertices).Unchanged)
                {
                    return true;
                }
            }

            return false;
        }

        private bool SameLoops(OldRegion region, WallRegion wanted, ObjectId layerId)
        {
            for (int index = 0; index < wanted.Loops.Count; index++)
            {
                if (!region.Loops.TryGetValue(index, out OldLine? line) || !(_tr.GetObject(line.Id, OpenMode.ForRead) is Polyline polyline)
                    || (polyline.LayerId != layerId && line.Drawn?.MovedLayer(polyline) != true)
                    || !(WallRegionReuse.Fit(wanted.Loops[index], line.Vertices, line.Closed, out bool reversed) is WallRegionLoop fit) || reversed
                    || !ReferenceEquals(fit, wanted.Loops[index]))
                {
                    return false;
                }
            }

            return true;
        }

        private bool SameHatch(OldRegion region, (string Pattern, double Scale, double Angle)? expected)
        {
            if (expected is null)
            {
                return region.Hatch is null;
            }

            if (region.Hatch is null)
            {
                return region.Unhatched;
            }

            if (!(_tr.GetObject(region.Hatch.Id, OpenMode.ForRead) is Hatch hatch))
            {
                return false;
            }

            RegionDrawn? drawn = region.Hatch.Drawn;
            return (hatch.LayerId == Layer(LayerIds.WallHatch) || drawn?.MovedLayer(hatch) == true)
                && (drawn != null || (hatch.Associative && hatch.NumberOfLoops == region.Loops.Count))
                && (UserPattern(hatch, drawn) || SamePattern(hatch, expected.Value))
                && !Behind(hatch, region.Loops.OrderBy(l => l.Key).Select(l => _tr.GetObject(l.Value.Id, OpenMode.ForRead)).OfType<Polyline>().ToList());
        }

        /// <summary>Hatch không còn phủ đúng nét biên (nét ngoài đứng đầu): layer hatch đang khóa / đóng băng thì AutoCAD không cho hatch chạy theo nét người dùng vừa kéo, dời.</summary>
        private static bool Behind(Hatch hatch, IReadOnlyList<Polyline> lines)
        {
            const double Shift = 1, Uncovered = 100; // mm, mm²
            if (lines.Count == 0 || Box(hatch) is not double[] at || Box(lines[0]) is not double[] around)
            {
                return false;
            }

            if (at.Where((v, i) => Math.Abs(v - around[i]) > Shift).Any())
            {
                return true;
            }

            try
            {
                return Math.Abs(hatch.Area - lines[0].Area + lines.Skip(1).Sum(l => l.Area)) > Uncovered;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return false; // hatch bản vẽ cũ không đọc được diện tích
            }
        }

        private static bool SamePattern(Hatch hatch, (string Pattern, double Scale, double Angle) expected) =>
            string.Equals(hatch.PatternName, expected.Pattern, StringComparison.OrdinalIgnoreCase)
            && Math.Abs(hatch.PatternScale - expected.Scale) <= 1e-9 * Math.Max(1, expected.Scale) && Math.Abs(hatch.PatternAngle - expected.Angle) <= 1e-9;

        /// <summary>Người dùng tự đổi mẫu / tỷ lệ / góc hatch (Properties, HATCHEDIT, SCALE cả hatch…).</summary>
        private static bool UserPattern(Hatch hatch, RegionDrawn? drawn) =>
            drawn != null && drawn.Pattern.Length > 0 && (hatch.IsGradient || !SamePattern(hatch, (drawn.Pattern, drawn.Scale, drawn.Angle)));

        // ---------- Vẽ ----------

        /// <summary>
        /// Vẽ các vùng đổi: (1) nét đang có đã đúng hình (người dùng vừa MOVE / COPY nó) → chính nét đó; (2) nét của vùng cũ cùng tường → sửa hình ngay trên nét; (3) không có → nét mới, theo
        /// màu / layer người dùng đã đặt cho vùng nó tách ra.
        /// </summary>
        private void Redraw(BlockTableRecord space, List<WantedRegion> wanted, OldObjects old, string level)
        {
            foreach (WantedRegion region in wanted)
            {
                for (int i = 0; i < region.Region.Loops.Count; i++)
                {
                    foreach (OldLine line in old.Lines.Where(l => !l.Used && l.Vertices.Count > 0).OrderBy(l => l.Copy))
                    {
                        if (!(WallRegionReuse.Fit(region.Region.Loops[i], line.Vertices, line.Closed, out bool reversed) is WallRegionLoop fit))
                        {
                            continue;
                        }

                        Take(region, i, line, fit, reversed);
                        break;
                    }
                }
            }

            foreach (WantedRegion region in wanted.Where(w => Dragged.Count > 0 && WallRegions.IsFinishKey(w.Region.Key)))
            {
                for (int i = 0; i < region.Region.Loops.Count; i++)
                {
                    WallRegionLoop loop = region.Region.Loops[i];
                    if (region.Lines[i] is null
                        && old.Lines.FirstOrDefault(l => !l.Used && Dragged.Contains(l.Handle) && WallRegionReuse.Near(loop, l.Vertices, l.Closed, DragSlack)) is OldLine dragged)
                    {
                        Take(region, i, dragged, loop, false); // đúng nét người dùng vừa kéo; lần sau là nét sửa tay (HandEdited)
                    }
                }
            }

            List<OldRegion> left = old.Regions.Values.Where(r => !r.Used && !r.Ghost && r.Data != null).ToList();
            List<OldRegion> gone = old.Regions.Values.Where(r => r.Ghost && r.Data != null).ToList();
            List<WallRegion> regions = wanted.Select(w => w.Region).ToList();
            List<(int Owner, int Like)> match = WallRegionReuse.Match(regions, left.Select(r => r.Data!).ToList());
            List<(int Owner, int Like)> ghost = WallRegionReuse.Match(regions, gone.Select(r => r.Data!).ToList());
            List<HandWork> byHand = left.Concat(gone).Select(ByHand).OfType<HandWork>().ToList();
            for (int i = 0; i < wanted.Count; i++)
            {
                WantedRegion region = wanted[i];
                region.From = match[i].Owner >= 0 ? left[match[i].Owner] : ghost[i].Like >= 0 ? gone[ghost[i].Like] : match[i].Like >= 0 ? left[match[i].Like] : null;
                List<HandWork> kept = byHand.Where(h => WallRegions.IsFinishKey(h.Data.Key) == WallRegions.IsFinishKey(region.Region.Key) && h.Data.WallIds.Any(region.Region.WallIds.Contains)).ToList();
                foreach (WallRegionLoop erased in kept.SelectMany(h => h.Erased))
                {
                    int hole = Enumerable.Range(0, region.Lines.Length).Skip(1)
                        .FirstOrDefault(k => region.Lines[k] is null && !region.Absent[k] && WallHandEdits.SameFigure(erased, region.Region.Loops[k]));
                    region.Absent[hole] = hole > 0;
                }

                List<int> open = Enumerable.Range(0, region.Lines.Length).Where(k => region.Lines[k] is null && !region.Absent[k]).ToList();
                OldRegion? owner = match[i].Owner >= 0 ? left[match[i].Owner] : null;
                if (open.Count == 0 || (owner is null && kept.Count == 0))
                {
                    continue;
                }

                List<OldLine> free = (owner?.Loops ?? new Dictionary<int, OldLine>()).Where(l => !l.Value.Used && l.Value.Vertices.Count > 0 && l.Key < owner!.Data!.Loops.Count).OrderBy(l => l.Key)
                    .Select(l => l.Value).ToList();
                List<WallRegionLoop> loops = free.Select(l => owner!.Data!.Loops[owner.Loops.First(o => ReferenceEquals(o.Value, l)).Key].ToLoop()).ToList();
                int[] lines = WallRegionReuse.MatchLoops(open.Select(k => region.Region.Loops[k]).ToList(), loops);
                List<WallRegionLoop> next = region.Region.Loops.ToList();
                for (int k = 0; k < open.Count; k++)
                {
                    if (lines[k] >= 0)
                    {
                        next[open[k]] = WallRegionReuse.Align(next[open[k]], loops[lines[k]], free[lines[k]].Vertices[0].Point);
                    }
                }

                HandDrawn?[] shapes = WallHandEdits.Merge(next, kept.SelectMany(h => h.Edits).ToList());
                for (int k = 0; k < open.Count; k++)
                {
                    int index = open[k];
                    if (lines[k] < 0)
                    {
                        region.Shape[index] = shapes[index];
                        continue;
                    }

                    OldLine line = free[lines[k]];
                    HandDrawn? shape = shapes[index]?.StartAt(line.Vertices[0].Point);
                    if (shape != null && WallHandEdits.SameFigure(shape.Points, shape.Closed, line.Vertices, line.Closed))
                    {
                        Take(region, index, line, next[index], false); // đúng nét người dùng đã sửa tay (HandEdited)
                        continue;
                    }

                    Take(region, index, line, next[index], true);
                    region.Shape[index] = shape;
                    region.Before[index] = loops[lines[k]];
                }
            }

            foreach (WantedRegion region in wanted)
            {
                Draw(space, region, old, level);
            }
        }

        /// <summary>Chỗ người dùng đã sửa tay trên một vùng cũ mà không đọc thành tường được.</summary>
        private sealed class HandWork
        {
            public HandWork(WallRegionData data, List<HandEdit> edits, List<WallRegionLoop> erased)
            {
                Data = data;
                Edits = edits;
                Erased = erased;
            }

            public WallRegionData Data { get; }

            /// <summary>Các khúc nét cắt hở, kéo lệch…</summary>
            public List<HandEdit> Edits { get; }

            /// <summary>Nét trong đã xóa riêng (hình tool vẽ lần trước).</summary>
            public List<WallRegionLoop> Erased { get; }
        }

        private HandWork? ByHand(OldRegion region)
        {
            if (OverwriteEdits || region.Broken || !(region.Data is WallRegionData data) || !region.Loops.TryGetValue(0, out OldLine? outer) || Read.Contains(outer.Handle))
            {
                return null;
            }

            var edits = new List<HandEdit>();
            var erased = new List<WallRegionLoop>();
            for (int index = 0; index < data.Loops.Count; index++)
            {
                WallRegionLoop was = data.Loops[index].ToLoop();
                if (!region.Loops.TryGetValue(index, out OldLine? line))
                {
                    erased.Add(was);
                }
                else if (line.Vertices.Count > 1 && (line.Closed == was.Open || !WallRegionEdits.InterpretDrawn(was, line.Vertices).Unchanged))
                {
                    edits.AddRange(WallHandEdits.Find(was, line.Vertices, line.Closed) ?? new List<HandEdit>());
                }
            }

            return edits.Count + erased.Count > 0 ? new HandWork(data, edits, erased) : null;
        }

        private static void Take(WantedRegion region, int index, OldLine line, WallRegionLoop loop, bool reshape)
        {
            line.Used = true;
            region.Lines[index] = line;
            region.Reshape[index] = reshape;
            var loops = region.Region.Loops.ToList();
            loops[index] = loop;
            region.Region = new WallRegion(region.Region.Key, loops);
        }

        /// <summary>Một vùng: polyline biên ngoài (mang dữ liệu vùng) + polyline lỗ, thẻ vòng (handle chính nó + biên ngoài + số vòng — W4), hatch liên kết các polyline đó (dưới cùng).</summary>
        private void Draw(BlockTableRecord space, WantedRegion wanted, OldObjects old, string level)
        {
            List<ObjectId> fresh = wanted.Wall is null ? _newFinish : _newCore;
            var lines = new List<Polyline?>();
            for (int i = 0; i < wanted.Region.Loops.Count; i++)
            {
                if (wanted.Absent[i])
                {
                    lines.Add(null);
                    continue;
                }

                WallRegionLoop loop = wanted.Region.Loops[i];
                HandDrawn? shape = wanted.Shape[i];
                if (wanted.Lines[i] is OldLine line)
                {
                    var polyline = (Polyline)_tr.GetObject(line.Id, OpenMode.ForWrite, false, true);
                    if (wanted.Reshape[i])
                    {
                        DimensionLinks.Loosen(_tr, polyline, shape is null
                            ? WallRegionReuse.SameCorners(line.Vertices.Select(v => v.Point).ToList(), wanted.Before[i], loop)
                            : WallHandEdits.SamePlaces(line.Vertices, shape.Points));
                        Reshape(polyline, loop, shape);
                    }

                    if (polyline.LayerId != wanted.LayerId && line.Drawn?.MovedLayer(polyline) != true)
                    {
                        LayerLinetypeScales.SetLayer(_tr, polyline, wanted.LayerId);
                    }

                    if (line.Copy)
                    {
                        fresh.Add(line.Id); // tường mới chép ra: xuống dưới như mọi tường vừa vẽ
                    }

                    lines.Add(polyline);
                    continue;
                }

                Polyline made = Line(loop, shape);
                made.SetDatabaseDefaults(_db);
                made.LayerId = wanted.LayerId;
                fresh.Add(_tr.AppendTo(space, made));
                made.SetByLayer();
                OldLine? like = wanted.From is null ? null : wanted.From.Loops.OrderBy(l => (l.Key == 0) == !loop.IsHole ? 0 : 1).ThenBy(l => l.Key).Select(l => l.Value).FirstOrDefault();
                if (like != null)
                {
                    Dress(made, like.Id, like.Drawn);
                }

                lines.Add(made);
            }

            bool loose = lines.Where((l, i) => l is null || (!l.Closed && !wanted.Region.Loops[i].Open)).Any(); // cắt hở / thiếu nét trong: hatch không bám nét được
            bool hatched = wanted.Hatch != null && DrawHatch(space, wanted, lines.OfType<Polyline>().ToList(), loose, old, level);
            if (wanted.Wall != null && wanted.Hatch is null)
            {
                WarnHatch(wanted.Wall);
            }

            long outer = lines[0]!.Handle.Value;
            for (int i = 0; i < lines.Count; i++)
            {
                if (!(lines[i] is Polyline line))
                {
                    continue;
                }

                Tag(line, wanted, level, outer, i, hatched, loose);
                if (i == 0)
                {
                    EnvelopeStore.Write(_tr, line, WallRegionStorage.Serializer.Wrap(WallRegionData.From(wanted.Region, level)));
                }
                else
                {
                    EnvelopeStore.StripData(_tr, line); // nét từng là biên ngoài
                }
            }
        }

        private void Tag(Entity line, WantedRegion wanted, string level, long outer, int index, bool hatched, bool loose = false) =>
            WallEntities.TagRegion(_tr, line, level, wanted.Region.Key, wanted.Region.Loops[index].IsHole ? WallEntities.RoleHole : WallEntities.RoleOuter, string.Empty, outer, index,
                new RegionDrawn { Layer = LayerName(wanted.LayerId), Hatched = index == 0 && hatched, Loose = index == 0 && hatched && loose });

        /// <summary>Nét của một vòng: hình tool tính (nét trát một mặt = nét hở, 02/12), hoặc hình có khúc người dùng sửa tay.</summary>
        private static Polyline Line(WallRegionLoop loop, HandDrawn? shape) =>
            shape is null ? EntityFactory.CreateArcPolyline(loop.Points, !loop.Open) : EntityFactory.CreatePolyline(shape.Points, shape.Closed);

        /// <summary>Đổi hình nét đang có, giữ nguyên mọi thứ khác (layer, màu, kiểu nét, bề rộng nét, cao độ).</summary>
        private static void Reshape(Polyline line, WallRegionLoop loop, HandDrawn? shape)
        {
            using (Polyline fresh = Line(loop, shape))
            {
                double width = Width(line);
                int old = line.NumberOfVertices;
                for (int i = 0; i < fresh.NumberOfVertices; i++)
                {
                    line.AddVertexAt(line.NumberOfVertices, fresh.GetPoint2dAt(i), fresh.GetBulgeAt(i), width, width);
                }

                for (int i = 0; i < old; i++)
                {
                    line.RemoveVertexAt(0);
                }

                line.Closed = fresh.Closed;
                line.Plinegen |= fresh.Plinegen;
                line.Normal = Vector3d.ZAxis;
            }
        }

        /// <summary>Bề rộng nét đều cả vòng (PEDIT › Width); không đều / không đặt → 0.</summary>
        private static double Width(Polyline line)
        {
            double width = line.NumberOfVertices > 0 ? line.GetStartWidthAt(0) : 0;
            return Enumerable.Range(0, line.NumberOfVertices).All(i => Math.Abs(line.GetStartWidthAt(i) - width) <= 1e-9 && Math.Abs(line.GetEndWidthAt(i) - width) <= 1e-9) ? width : 0;
        }

        /// <summary>Nét mới theo màu, kiểu nét, độ dày… của nét <paramref name="like"/> người dùng đang dùng; layer chỉ theo khi người dùng đã tự chuyển layer nét đó.</summary>
        private void Dress(Entity made, ObjectId like, RegionDrawn? drawn)
        {
            var source = (Entity)_tr.GetObject(like, OpenMode.ForRead, true);
            ObjectId layerId = drawn?.MovedLayer(source) == true ? source.LayerId : made.LayerId;
            made.SetPropertiesFrom(source);
            made.LayerId = layerId;
            made.Visible = true;
            if (made is Polyline line && source is Polyline old && Width(old) is double width && width > 0)
            {
                line.ConstantWidth = width;
            }
        }

        /// <summary>
        /// Hatch liên kết của vùng (đối tác kéo grip polyline → hatch chạy theo — người dùng chốt 10/11). Hatch đang có → đổi biên ngay trên nó, mẫu / tỷ lệ / góc người dùng tự đổi giữ nguyên;
        /// người dùng đã xóa hatch → để trống. Trả true = vùng này tool có hatch (kể cả khi người dùng đã xóa).
        /// </summary>
        /// <param name="loose">Nét biên đang cắt hở / thiếu nét trong → hatch tô đúng thân tường, không liên kết (<see cref="FillOpened"/>).</param>
        private bool DrawHatch(BlockTableRecord space, WantedRegion wanted, List<Polyline> lines, bool loose, OldObjects old, string level)
        {
            var ids = new HashSet<ObjectId>(lines.Select(l => l.ObjectId));
            OldHatch? current = old.Hatches.Where(h => !h.Used && h.Bounds.Overlaps(ids)).OrderBy(h => h.Copy).FirstOrDefault();
            OldRegion? home = Home(wanted, old);
            OldRegion? like = home ?? wanted.From;
            if (current is null && like?.Hatch is { Used: false } own && (home != null || like.Ghost))
            {
                current = own; // hatch đã mất liên kết: người dùng gỡ, hoặc nét biên vừa bị xóa
            }

            if (current is null && like?.Unhatched == true && like.Data?.Key == wanted.Region.Key)
            {
                return true; // người dùng đã xóa hatch
            }

            (string pattern, double scale, double angle) = wanted.Hatch!.Value;
            Hatch hatch;
            bool made = current is null;
            if (current is null)
            {
                hatch = new Hatch();
                hatch.SetDatabaseDefaults(_db);
                hatch.LayerId = Layer(LayerIds.WallHatch);
                _newHatch.Add(_tr.AppendTo(space, hatch)); // dưới nét — SendBack cuối lần dựng tầng
                hatch.SetByLayer();
            }
            else
            {
                current.Used = true;
                hatch = (Hatch)_tr.GetObject(current.Id, OpenMode.ForWrite, false, true);
                if (current.Copy)
                {
                    _newHatch.Add(current.Id);
                }

                if (hatch.LayerId != Layer(LayerIds.WallHatch) && current.Drawn?.MovedLayer(hatch) != true)
                {
                    hatch.LayerId = Layer(LayerIds.WallHatch);
                }
            }

            try
            {
                bool changed = made;
                RegionDrawn? user = null; // người dùng tự đổi mẫu: thẻ vẫn ghi mẫu tool đặt
                if (made)
                {
                    EntityFactory.SetPattern(hatch, pattern, scale, angle);
                    if ((like?.Hatch ?? like?.GoneHatch) is OldHatch sample && _tr.GetObject(sample.Id, OpenMode.ForRead, true) is Hatch source)
                    {
                        Dress(hatch, sample.Id, sample.Drawn);
                        if (like!.Data?.Key == wanted.Region.Key && !source.IsGradient && UserPattern(source, sample.Drawn))
                        {
                            EntityFactory.SetPattern(hatch, source.PatternName, source.PatternScale, source.PatternAngle, true);
                            user = new RegionDrawn { Pattern = pattern, Scale = scale, Angle = angle };
                        }
                    }
                }
                else if (!SamePattern(hatch, wanted.Hatch.Value) && (like?.Data?.Key != wanted.Region.Key || !UserPattern(hatch, current!.Drawn)))
                {
                    EntityFactory.SetPattern(hatch, pattern, scale, angle, true); // tool đổi vật liệu / mật độ
                    changed = true;
                }
                else if (current!.Drawn != null && UserPattern(hatch, current.Drawn))
                {
                    user = current.Drawn;
                }

                if (loose)
                {
                    EntityFactory.SetLoops(hatch, wanted.Region.Loops.Select(WallHandEdits.Shown));
                    changed = true;
                }
                else if (made || !current!.Bounds.SetEquals(ids) || hatch.NumberOfLoops != lines.Count || wanted.Reshape.Contains(true) || Behind(hatch, lines))
                {
                    Bound(hatch, lines);
                    changed = true;
                }

                if (changed)
                {
                    hatch.EvaluateHatch(true);
                }

                TagHatch(hatch, wanted.Region.Key, level, lines[0].Handle.Value, user);
                return true;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                hatch.Erase();
                Warnings.Add($"Tường {wanted.Wall!.Name}: không tạo được hatch ({ex.ErrorStatus}) — vẽ không hatch.");
                return false;
            }
        }

        /// <summary>Vùng cũ đang giữ biên ngoài của <paramref name="wanted"/>; nét chép → vùng gốc của bản chép (người dùng xóa hatch rồi mới chép: bản chép cũng không hatch).</summary>
        private static OldRegion? Home(WantedRegion wanted, OldObjects old)
        {
            if (!(wanted.Lines[0] is OldLine line))
            {
                return null;
            }

            return line.Copy
                ? line.Drawn != null && old.Regions.TryGetValue(line.Drawn.Self, out OldRegion? source) ? source : null
                : old.Regions.Values.FirstOrDefault(r => r.Loops.ContainsValue(line));
        }

        /// <summary>OOPS đưa nét biên trở lại: hatch cũ của vùng đó (đang tô vùng khác thì nhả ra) liên kết lại với đúng các nét của nó.</summary>
        public void Rebind(ObjectId hatchId, long outer)
        {
            if (hatchId.IsErased || !_db.TryGetObjectId(new Handle(outer), out ObjectId outerId) || outerId.IsErased || !(_tr.GetObject(outerId, OpenMode.ForRead) is Polyline boundary)
                || !(_tr.GetObject(hatchId, OpenMode.ForWrite, false, true) is Hatch hatch) || !(WallEntities.RegionTag(boundary) is { } tag) || !(WallEntities.Drawn(hatch) is RegionDrawn drawn))
            {
                return;
            }

            List<Polyline> lines = ((BlockTableRecord)_tr.GetObject(boundary.OwnerId, OpenMode.ForRead)).Cast<ObjectId>().Where(id => !id.IsErased && id.ObjectClass.IsDerivedFrom(CurveClass))
                .Select(id => _tr.GetObject(id, OpenMode.ForRead)).OfType<Polyline>().Select(line => (Line: line, Loop: WallEntities.RegionLoopTag(line)))
                .Where(l => l.Loop is { } loop && loop.Outer == outer && loop.Self == l.Line.Handle.Value).OrderBy(l => l.Loop!.Value.Index).Select(l => l.Line).ToList();
            try
            {
                Bound(hatch, lines);
                hatch.EvaluateHatch(true);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return; // nét biên không khép: lượt dựng vùng lo tiếp
            }

            drawn.Outer = outer;
            drawn.Box = Box(hatch);
            WallEntities.TagRegion(_tr, hatch, tag.Level, tag.Key, WallEntities.RoleHatch, drawn: drawn);
        }

        /// <summary>
        /// Nét biên vừa bị cắt hở (BREAK, TRIM…) / mất nét trong: hatch liên kết của AutoCAD tô thành hình lạ, lấn cả vào phòng → tô lại đúng thân tường như trước đó, thôi liên kết (ghi
        /// <see cref="RegionDrawn.Loose"/>: nét đủ lại thì nối lại). Màu, mẫu, layer giữ nguyên.
        /// </summary>
        public void FillOpened(long outer)
        {
            if (!_db.TryGetObjectId(new Handle(outer), out ObjectId outerId) || outerId.IsErased || !(_tr.GetObject(outerId, OpenMode.ForRead) is Polyline boundary)
                || !(WallEntities.ReadRegion(_tr, boundary) is WallRegionData data))
            {
                return;
            }

            List<ObjectId> hatches;
            using (ObjectIdCollection reactors = boundary.GetPersistentReactorIds())
            {
                hatches = reactors.Cast<ObjectId>().Where(id => !id.IsNull && !id.IsErased && id.ObjectClass.IsDerivedFrom(HatchClass)).ToList();
            }

            bool loose = false;
            foreach (ObjectId id in hatches)
            {
                if (!(_tr.GetObject(id, OpenMode.ForRead) is Hatch { Associative: true } hatch) || !(WallEntities.Drawn(hatch) is RegionDrawn drawn) || drawn.Self != hatch.Handle.Value
                    || !hatch.GetAssociatedObjectIds().Contains(outerId))
                {
                    continue; // hatch người dùng tự tô
                }

                hatch = (Hatch)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                try
                {
                    EntityFactory.SetLoops(hatch, data.Loops.Select(l => WallHandEdits.Shown(l.ToLoop())));
                    hatch.EvaluateHatch(true);
                    loose = true;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không tô lại được: để hatch như AutoCAD đang vẽ.
                }
            }

            if (loose && WallEntities.RegionTag(boundary) is { } tag && WallEntities.RegionLoopTag(boundary) is { } loop)
            {
                RegionDrawn line = WallEntities.Drawn(boundary) ?? new RegionDrawn { Hatched = true };
                line.Loose = true;
                WallEntities.TagRegion(_tr, _tr.ForWriting(boundary), tag.Level, tag.Key, tag.Role, tag.WallId, loop.Outer, loop.Index, line);
            }
        }

        /// <summary>Hatch lấy các polyline này làm biên, có liên kết.</summary>
        private static void Bound(Hatch hatch, List<Polyline> lines)
        {
            if (hatch.NumberOfLoops > 0)
            {
                hatch.RemoveAssociatedObjectIds();
                while (hatch.NumberOfLoops > 0)
                {
                    hatch.RemoveLoopAt(hatch.NumberOfLoops - 1);
                }
            }

            hatch.Associative = true;
            for (int i = 0; i < lines.Count; i++)
            {
                hatch.AppendLoop(i == 0 ? HatchLoopTypes.External : HatchLoopTypes.Default, new ObjectIdCollection { lines[i].ObjectId }); // External: Properties đọc được diện tích hatch
            }
        }

        /// <param name="user">Người dùng đã tự đổi mẫu: giữ mẫu tool đặt lần trước trong thẻ (để vẫn biết là người dùng đổi); null = mẫu đang có là của tool.</param>
        private void TagHatch(Hatch hatch, string key, string level, long outer, RegionDrawn? user) =>
            WallEntities.TagRegion(_tr, hatch, level, key, WallEntities.RoleHatch, drawn: new RegionDrawn
            {
                Outer = outer,
                Layer = LayerName(Layer(LayerIds.WallHatch)),
                Pattern = user?.Pattern ?? hatch.PatternName,
                Scale = user?.Scale ?? hatch.PatternScale,
                Angle = user?.Angle ?? hatch.PatternAngle,
                Box = Box(hatch),
            });

        /// <summary>Nét trát / nắp trát / vữa bọc má cửa của một tường — nét rời trên layer trát, vẽ lại cùng vùng.</summary>
        private void DrawFinishes(BlockTableRecord space, Wall wall, WallShape shape, string level, OldObjects old)
        {
            void Add(Entity entity, string layerId)
            {
                string layer = LayerName(Layer(layerId));
                int same = old.Finishes.FindIndex(f => f.WallId == wall.Id && f.Drawn?.Layer == layer && !Strayed(f.Id, f.Drawn));
                entity.SetDatabaseDefaults(_db);
                entity.LayerId = Layer(layerId);
                _newFinish.Add(_tr.AppendTo(space, entity));
                entity.SetByLayer();
                if (same >= 0)
                {
                    Dress(entity, old.Finishes[same].Id, old.Finishes[same].Drawn); // màu / layer người dùng đã đặt cho nét trát tường này
                }

                WallEntities.TagRegion(_tr, entity, level, WallRegions.KeyOf(wall), WallEntities.RoleFinish, wall.Id, drawn: new RegionDrawn { Layer = layer, Box = Box(entity) });
            }

            foreach (WallPiece piece in shape.LeftFinishPieces)
            {
                Add(EntityFactory.CreateArcPolyline(piece.Points, piece.Closed), FinishLayer(wall.Finishes.Left));
            }

            foreach (WallPiece piece in shape.RightFinishPieces)
            {
                Add(EntityFactory.CreateArcPolyline(piece.Points, piece.Closed), FinishLayer(wall.Finishes.Right));
            }

            foreach ((Segment2 cap, bool left) in shape.FinishCaps)
            {
                Add(EntityFactory.CreateLine(cap), FinishLayer(left ? wall.Finishes.Left : wall.Finishes.Right));
            }
        }

        private static string FinishLayer(WallFinish finish) =>
            finish.Type == FinishType.Outer ? LayerIds.FinishOuter : LayerIds.FinishInner;

        // ---------- Dọn ----------

        /// <summary>
        /// Đối tượng vùng không còn dùng → xóa; riêng thứ người dùng đã tách ra (mảnh do EXPLODE, hatch / nét trát rời dời hoặc chép riêng đi chỗ khác) → gỡ thẻ, thành nét của người dùng.
        /// </summary>
        private void Sweep(OldObjects old)
        {
            var lines = new HashSet<ObjectId>(old.Lines.Select(l => l.Id));
            foreach (ObjectId id in old.Pieces
                .Concat(old.Hatches.Where(h => !h.Used && !h.Bounds.Overlaps(lines) && Strayed(h.Id, h.Drawn)).Select(h => h.Id))
                .Concat(old.Finishes.Where(f => Strayed(f.Id, f.Drawn)).Select(f => f.Id)).ToList())
            {
                WallEntities.Untag(_tr, (Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true));
                lines.Add(id);
            }

            foreach (ObjectId id in old.Hatches.Where(h => !h.Used && !lines.Contains(h.Id)).Select(h => h.Id) // hatch liên kết trước, biên sau
                .Concat(old.Lines.Where(l => !l.Used).Select(l => l.Id)).Concat(old.Finishes.Select(f => f.Id).Where(i => !lines.Contains(i))).Concat(old.Unknown).ToList())
            {
                Swept.Add(id);
                _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase(); // layer khóa vẫn xóa được
            }
        }

        /// <summary>Đang nằm chỗ khác lúc tool vẽ: người dùng đã dời / chép riêng nó.</summary>
        private bool Strayed(ObjectId id, RegionDrawn? drawn) => drawn?.MovedBox(Box(id)) == true;

        private double[]? Box(ObjectId id) => Box((Entity)_tr.GetObject(id, OpenMode.ForRead));

        private static double[]? Box(Entity entity)
        {
            try
            {
                Extents3d box = entity.GeometricExtents;
                return new[] { box.MinPoint.X, box.MinPoint.Y, box.MaxPoint.X, box.MaxPoint.Y };
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // hatch rỗng
            }
        }

        private string LayerName(ObjectId layerId) => ((LayerTableRecord)_tr.GetObject(layerId, OpenMode.ForRead)).Name;
    }
}
