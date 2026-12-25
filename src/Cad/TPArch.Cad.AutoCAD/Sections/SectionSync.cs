using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Sections;
using TPArch.Core.Walls;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Cad.AutoCAD.Sections
{
    /// <summary>
    /// Nhận lại cấu kiện vẽ rời sau khi người dùng sửa bằng lệnh AutoCAD (AGENTS.md mục 29, 37 — tự do tuyệt đối): HÌNH TRÊN BẢN VẼ LUÔN ĐÚNG, tool chỉ đọc lại số đo và cho lớp vữa / hatch đi
    /// theo. Không bao giờ đặt hình về chỗ cũ, không đổi màu / layer, không vẽ lại thứ người dùng đã xóa.
    /// <list type="bullet">
    /// <item>MOVE / ROTATE / MIRROR / SCALE / STRETCH / grip: đọc lại số đo; lớp vữa còn áp mặt → giữ; bị bỏ lại (chỉ dời nét bao) → đưa theo; người dùng đã sửa tay → thành nét thường, để yên.</item>
    /// <item>COPY / dán: bản chép thành cấu kiện riêng, nhận hatch + lớp vữa chép theo; chép thiếu → vẽ bù.</item>
    /// <item>Hở / cắt đứt (TRIM, BREAK, PEDIT mở): thành nét thường, giữ nguyên hình.</item>
    /// <item>Xóa: hatch + lớp vữa xóa theo; EXPLODE, JOIN, BLOCK…: giữ lại thành nét thường. OOPS: vẽ lại hatch + lớp vữa.</item>
    /// <item>Cửa, hốc: tường chỗ cũ liền lại, chỗ mới hở; dời / chép cả cụm tường + cửa thì không đụng gì. Tường người dùng đã sửa khác lúc khoét thì để yên.</item>
    /// <item>Trần: kéo một mép, một tấm đứng thì phần còn lại của tấm đi theo, chỗ người dùng thả giữ nguyên; khung xương, đèn, ty treo theo hình mới. Sửa thành hình khác hẳn (thêm đỉnh, trần dốc) thì hình đó giữ nguyên, khung xương và ty treo vẫn theo mặt trên của nó.</item>
    /// <item>Thân cửa (block — bấm vào cửa là trúng nó): dời, xoay, lật, chép, xóa riêng thân = làm với CẢ CỬA. EXPLODE thân → nét thường, ô cửa và chỗ hở giữ nguyên.</item>
    /// </list>
    /// </summary>
    public static class SectionSync
    {
        private static readonly RXClass HatchClass = RXObject.GetClass(typeof(Hatch));

        /// <summary>Lệnh XÓA thật (nét bao mất thì hatch + vữa cũng đi); lệnh khác làm mất nét bao là BIẾN nó thành thứ khác → giữ phần còn lại. Rỗng = LISP xóa.</summary>
        private static readonly HashSet<string> Erasers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { string.Empty, "ERASE", "CUTCLIP", "CUTBASE" };

        /// <summary>Có gì phải nhận lại không (chỉ đọc, chạy lúc AutoCAD rảnh).</summary>
        public static bool Needed(Transaction tr, Database db, ICollection<long> scope)
        {
            foreach (long handle in scope)
            {
                if (!(Open(tr, db, handle) is DBObject obj))
                {
                    continue;
                }

                if (IsDebris(obj))
                {
                    if (!obj.IsErased && InSpace(tr, db, obj))
                    {
                        return true;
                    }
                }
                else if (obj is BlockReference body)
                {
                    if (SectionEntities.ReadFollower(body) is SectionFollower own && StateOf(tr, db, body, own, Erasing(EditSync.LastCommand(db))) != BodyState.Fine)
                    {
                        return true;
                    }
                }
                else if (SectionEntities.ReadMark(obj) is SectionMark mark)
                {
                    if (obj.IsErased)
                    {
                        if (mark.Self == handle && (mark.Data?.Hole?.Bed != null || SectionEntities.Handles(mark).Any(h => Follows(tr, db, h, handle))))
                        {
                            return true;
                        }
                    }
                    else if (InSpace(tr, db, obj)
                        && (mark.Self != handle || EditSync.WasRestored(db, handle) || !string.Equals(mark.Shape, PolylineShapes.Of((Polyline)obj), StringComparison.Ordinal)))
                    {
                        return true;
                    }
                }
                else if (!obj.IsErased && IsOrphan(tr, db, obj) && InSpace(tr, db, obj))
                {
                    return true; // lớp vữa chép lẻ
                }
            }

            return false;
        }

        /// <param name="retype">Số đo vừa đổi → chọn lại kiểu khớp cỡ (module giữ danh sách kiểu); null = bỏ qua.</param>
        /// <returns>Số cấu kiện đã nhận lại.</returns>
        public static int Run(SectionWriter writer, Transaction tr, Database db, ICollection<long> scope, string lastCommand, Action<SectionPart>? retype)
        {
            bool erasing = Erasing(lastCommand), others = false;
            List<BitWork> holes = new List<BitWork>(), ceilings = new List<BitWork>(); // xét chỗ đứng SAU khi mọi tường trong lượt đã nhận lại
            var gone = new List<(SectionPart Part, List<Vector2> Outline)>();
            void Take(BitWork work)
            {
                if (work.Part.IsCeiling)
                {
                    ceilings.Add(work);
                    return;
                }

                if (SectionWriter.Read(work.Carrier, work.Part))
                {
                    retype?.Invoke(work.Part);
                }

                holes.Add(work);
            }

            HashSet<long> done = ByBody(writer, tr, db, scope, erasing, Take, gone); // nét bao đã xong nhờ thân cửa của nó
            int count = done.Count;
            List<(Entity Item, SectionFollower Mark)> loose = Loose(tr, db, scope);
            foreach (long handle in scope.OrderBy(h => h).Where(h => !done.Contains(h)).ToList())
            {
                DBObject? obj = Open(tr, db, handle);
                if (IsDebris(obj) && !obj!.IsErased && InSpace(tr, db, obj))
                {
                    SectionEntities.Release(tr, (Entity)obj); // mảnh của nét bao / lớp vữa vừa phá: nét thường
                    continue;
                }

                if (!(obj is Polyline carrier) || !(SectionEntities.ReadMark(carrier) is SectionMark mark))
                {
                    continue;
                }

                if (carrier.IsErased)
                {
                    if (mark.Self == handle)
                    {
                        count += Removed(tr, db, carrier, mark, erasing) ? 1 : 0;
                        others |= mark.Data?.Hole is null;
                        if (erasing && mark.Data?.Hole?.Bed != null)
                        {
                            gone.Add((mark.Data, PolylineShapes.Parse(mark.Shape)));
                        }
                    }

                    continue;
                }

                if (!InSpace(tr, db, carrier))
                {
                    continue; // nằm trong định nghĩa block không đang mở: để yên
                }

                if (!carrier.Closed || carrier.NumberOfVertices < 3 || !(SectionEntities.Read(tr, carrier) is SectionPart part))
                {
                    if (mark.Self == handle)
                    {
                        ReleaseAll(tr, carrier, mark);
                    }
                    else
                    {
                        SectionEntities.Release(tr, carrier); // mảnh cắt ra từ nét bao: nét thường
                    }

                    count++;
                }
                else if (SectionBits.Has(part))
                {
                    BitWork? work = mark.Self != handle ? CopiedBits(writer, tr, db, carrier, mark, part, loose)
                        : EditSync.WasRestored(db, handle) ? RestoredBits(writer, tr, db, carrier, mark, part)
                        : !string.Equals(mark.Shape, PolylineShapes.Of(carrier), StringComparison.Ordinal) ? FollowedBits(writer, tr, carrier, mark, part) : null;
                    if (work != null)
                    {
                        Take(work);
                        count++;
                    }
                }
                else if (mark.Self != handle)
                {
                    Copied(writer, tr, db, carrier, mark, part, loose, retype);
                    count++;
                }
                else if (EditSync.WasRestored(db, handle))
                {
                    Restored(writer, tr, carrier, mark, part);
                    EditSync.ForgetRestored(db, handle);
                    count++;
                }
                else if (!string.Equals(mark.Shape, PolylineShapes.Of(carrier), StringComparison.Ordinal))
                {
                    Followed(writer, tr, carrier, mark, part, retype);
                    count++;
                }
            }

            foreach ((Entity item, SectionFollower mark) in loose.Where(l => l.Mark.IsBody).ToList())
            {
                if (CopiedBody(writer, tr, db, (BlockReference)item, mark, loose) is BitWork work)
                {
                    Take(work);
                    count++;
                }
            }

            if (ceilings.Count > 0)
            {
                Hang(writer, ceilings);
            }

            if (holes.Count + gone.Count > 0)
            {
                Reseat(writer, tr, db, holes, gone, others);
            }

            foreach ((Entity item, SectionFollower _) in loose)
            {
                SectionEntities.Release(tr, item); // vữa chép lẻ, không thuộc cấu kiện nào: nét thường
            }

            return count;
        }

        private static bool Erasing(string? command) => Erasers.Contains(command ?? string.Empty);

        private enum BodyState
        {
            /// <summary>Đúng chỗ, hoặc đi cùng nét bao (nét bao lo).</summary>
            Fine,

            /// <summary>Người dùng xóa thân cửa = xóa cả cửa.</summary>
            Erased,

            /// <summary>OOPS đưa thân cửa về, nét bao tool xóa theo chưa về.</summary>
            Restored,

            /// <summary>Chỉ thân cửa bị dời / xoay / lật / co giãn.</summary>
            Moved,

            /// <summary>Bản chép, hoặc nét bao đã mất.</summary>
            Loose,
        }

        /// <summary>Chuyện gì vừa xảy ra với một thân cửa (chỉ đọc).</summary>
        private static BodyState StateOf(Transaction tr, Database db, BlockReference body, SectionFollower mark, bool erasing)
        {
            long handle = body.Handle.Value;
            Polyline? carrier = Open(tr, db, mark.Owner) as Polyline;
            SectionMark? own = SectionEntities.ReadMark(carrier);
            bool ours = own != null && own.Self == mark.Owner && own.Layers.Exists(l => l.Handle == handle);
            if (body.IsErased)
            {
                return ours && erasing && !carrier!.IsErased ? BodyState.Erased : BodyState.Fine;
            }

            if (!InSpace(tr, db, body))
            {
                return BodyState.Fine; // nằm trong định nghĩa block không đang mở: để yên
            }

            if (!ours)
            {
                return BodyState.Loose;
            }

            if (carrier!.IsErased)
            {
                return EditSync.WasRestored(db, handle) ? BodyState.Restored : BodyState.Fine;
            }

            return mark.Shape != SectionEntities.ShapeOf(body) && own!.Shape == PolylineShapes.Of(carrier) ? BodyState.Moved : BodyState.Fine;
        }

        /// <summary>
        /// Thân cửa bị đụng tới mà nét bao thì không: bấm vào cửa là trúng thân (một block), nên dời / xoay / lật / xóa thân là dời / xoay / lật / xóa CẢ CỬA.
        /// </summary>
        /// <returns>Nét bao đã xét xong.</returns>
        private static HashSet<long> ByBody(SectionWriter writer, Transaction tr, Database db, ICollection<long> scope, bool erasing, Action<BitWork> take, List<(SectionPart Part, List<Vector2> Outline)> gone)
        {
            var done = new HashSet<long>();
            foreach (long handle in scope.OrderBy(h => h).ToList())
            {
                if (!(Open(tr, db, handle) is BlockReference body) || !(SectionEntities.ReadFollower(body) is SectionFollower mark))
                {
                    continue;
                }

                BodyState state = StateOf(tr, db, body, mark, erasing);
                if (state == BodyState.Fine || state == BodyState.Loose)
                {
                    continue;
                }

                var carrier = (Polyline)tr.GetObject(IdOf(db, mark.Owner), OpenMode.ForWrite, true, true);
                SectionMark own = SectionEntities.ReadMark(carrier)!;
                if (state == BodyState.Erased)
                {
                    if (own.Data?.Hole?.Bed != null)
                    {
                        gone.Add((own.Data, PolylineShapes.Parse(own.Shape)));
                    }

                    writer.Erase(carrier);
                    done.Add(mark.Owner);
                    continue;
                }

                if (state == BodyState.Restored)
                {
                    Unerase(tr, db, carrier, own);
                    EditSync.ForgetRestored(db, handle);
                }

                if (!(SectionEntities.Read(tr, carrier) is SectionPart part))
                {
                    continue;
                }

                BitWork? work = state == BodyState.Restored ? RestoredBits(writer, tr, db, carrier, own, part) : MovedBody(writer, tr, carrier, own, part, mark, SectionEntities.PoseOf(body));
                if (work != null)
                {
                    take(work);
                    done.Add(mark.Owner);
                }
            }

            return done;
        }

        /// <summary>Đưa lại nét bao và thứ đi theo mà tool đã xóa cùng thân cửa.</summary>
        private static void Unerase(Transaction tr, Database db, Polyline carrier, SectionMark mark)
        {
            carrier.Erase(false);
            UneraseBits(tr, db, mark);
        }

        private static void UneraseBits(Transaction tr, Database db, SectionMark mark)
        {
            foreach (long handle in SectionEntities.Handles(mark))
            {
                if (Open(tr, db, handle) is Entity entity && entity.IsErased && SectionEntities.ReadFollower(entity)?.Owner == mark.Self)
                {
                    ((Entity)tr.GetObject(entity.ObjectId, OpenMode.ForWrite, true, true)).Erase(false);
                }
            }
        }

        /// <summary>Nét bao theo thân cửa vừa bị dời riêng, rồi như người dùng vừa dời cả cửa.</summary>
        private static BitWork? MovedBody(SectionWriter writer, Transaction tr, Polyline carrier, SectionMark mark, SectionPart part, SectionFollower follower, SectionPose now)
        {
            if (!(SectionPose.Of(PolylineShapes.Parse(follower.Shape)) is SectionPose was) || !(SectionBody.Follow(part, PolylineShapes.Vertices(carrier), was, now) is (SectionPart after, List<Vector2> outline)))
            {
                return null;
            }

            PolylineShapes.SetBulges(carrier, PolylineShapes.HasArc(carrier) ? Carried(PolylineShapes.Bulges(carrier), was, now) : Straight(outline));
            BitWork work = FollowedBits(writer, tr, carrier, mark, part);
            work.Part.Hole!.Offset = after.Hole!.Offset;
            return work;
        }

        private static List<BulgePoint> Straight(IEnumerable<Vector2> points) => points.Select(p => new BulgePoint(p, 0)).ToList();

        /// <summary>Ô người dùng đã vẽ cong: đi nguyên dáng theo thân cửa; lật thì cung đổi chiều.</summary>
        private static List<BulgePoint> Carried(IEnumerable<BulgePoint> outline, SectionPose was, SectionPose now)
        {
            int turn = was.X.Cross(was.Y) < 0 != now.X.Cross(now.Y) < 0 ? -1 : 1;
            return outline.Select(p => new BulgePoint(now.Carry(was, p.Point), p.Bulge * turn)).ToList();
        }

        /// <summary>
        /// Người dùng chỉ chép thân cửa (bấm vào cửa rồi COPY, dán sang bản vẽ khác): dựng lại nét bao ở chỗ mới, tường hở ra, lanh tô và vữa bọc vẽ bù. Không đủ dữ liệu → null, thân thành block
        /// thường.
        /// </summary>
        private static BitWork? CopiedBody(SectionWriter writer, Transaction tr, Database db, BlockReference body, SectionFollower follower, List<(Entity Item, SectionFollower Mark)> loose)
        {
            List<BulgePoint> from = PolylineShapes.ParseBulges(follower.Outline);
            if (!(follower.Hole is SectionPart part) || !(SectionPose.Of(PolylineShapes.Parse(follower.Shape)) is SectionPose was))
            {
                return null;
            }

            Polyline? source = SourceOf(tr, db, follower.Owner, part.Id);
            if (source != null && SectionEntities.ReadMark(source) is SectionMark mark)
            {
                SectionHoles.MarkMissing(part, PolylineShapes.Vertices(source), writer.Alive(source, mark).Keys); // chép đúng những nét bản gốc đang có
            }

            part.Hole!.Sample = SampleOf(tr, source, part.Hole, body);
            SectionPose now = SectionEntities.PoseOf(body);
            if (!(SectionBody.Follow(part, from.Select(p => p.Point).ToList(), was, now) is (SectionPart after, List<Vector2> outline)))
            {
                return null;
            }

            after.Id = Guid.NewGuid().ToString("N");
            Polyline carrier = writer.CreateOutline(body.OwnerId, source, after, from.Exists(p => Math.Abs(p.Bulge) > 1e-6) ? Carried(from, was, now) : Straight(outline));
            loose.RemoveAll(l => l.Item.ObjectId == body.ObjectId);
            Dictionary<string, ObjectId> alive = Adopt(tr, loose, follower.Owner, SectionHoles.Bits(after, outline));
            alive[SectionHoles.Body] = body.ObjectId;
            return new BitWork(carrier, after, alive);
        }

        /// <summary>Nét của mẫu cửa: theo ô gốc; ô gốc đã mất (dán từ bản vẽ khác) thì đọc lại từ chính block thân.</summary>
        private static DoorSample? SampleOf(Transaction tr, Polyline? source, SectionHole hole, BlockReference body)
        {
            if (hole.Sample is null)
            {
                return null;
            }

            if (source != null && SectionEntities.Read(tr, source)?.Hole?.Sample is DoorSample own)
            {
                return own;
            }

            var definition = (BlockTableRecord)tr.GetObject(ToolBlocks.DefinitionOf(body), OpenMode.ForRead);
            return DoorBlockRecords.Read(tr, definition) is DoorBlockInfo info && DoorSamples.FromBlockInfo(info, DoorSampleReader.Read(tr, definition.Cast<ObjectId>().ToList(), notes: true)) is DoorSample read
                ? read : hole.Sample;
        }

        /// <summary>Một cửa / hốc / trần vừa được dời, chép, đưa lại: dữ liệu bây giờ, chỗ cũ, nét còn dùng được.</summary>
        private sealed class BitWork
        {
            public BitWork(Polyline carrier, SectionPart part, Dictionary<string, ObjectId> alive)
            {
                Carrier = carrier;
                Part = part;
                Alive = alive;
                Outline = PolylineShapes.Vertices(carrier);
            }

            public Polyline Carrier { get; }

            public SectionPart Part { get; }

            public List<Vector2> Outline { get; }

            public Dictionary<string, ObjectId> Alive { get; }

            /// <summary>Lúc còn khoét tường ở chỗ cũ; null = ô mới có.</summary>
            public SectionPart? Before { get; set; }

            public List<Vector2>? From { get; set; }

            public bool? Adapt { get; set; }
        }

        private static BitWork FollowedBits(SectionWriter writer, Transaction tr, Polyline carrier, SectionMark mark, SectionPart part)
        {
            List<Vector2> from = PolylineShapes.Parse(mark.Shape);
            Dictionary<string, ObjectId> alive = writer.Alive(carrier, mark);
            foreach (long handle in SectionEntities.Handles(mark))
            {
                if (SectionEntities.TryOpen(tr, carrier.Database, handle, out DBObject? obj) && SectionEntities.ReadFollower(obj)?.Owner == mark.Self && !alive.ContainsValue(obj!.ObjectId))
                {
                    SectionEntities.Release(tr, (Entity)obj); // người dùng đã sửa tay nét này: từ đây là nét của họ
                }
            }

            SectionBits.MarkMissing(part, PolylineShapes.ParseBulges(mark.Shape), alive.Keys);
            var work = new BitWork(carrier, part.Clone(), alive) { Before = part, From = from };
            SectionEntities.Rescale(work.Part, from, work.Outline);
            return work;
        }

        /// <summary>Bản chép nhận thân cửa, lanh tô, khung xương, ty treo chép theo; chép thiếu (chỉ chép nét bao) thì vẽ bù đúng những thứ bản gốc đang có.</summary>
        private static BitWork CopiedBits(SectionWriter writer, Transaction tr, Database db, Polyline carrier, SectionMark mark, SectionPart part, List<(Entity Item, SectionFollower Mark)> loose)
        {
            Polyline? source = SourceOf(tr, db, mark.Self, mark.Id);
            ICollection<string> had = source is null ? mark.Layers.Select(l => l.Side).ToList() : (ICollection<string>)writer.Alive(source, mark).Keys;
            List<Vector2> from = PolylineShapes.Parse(mark.Shape), outline = PolylineShapes.Vertices(carrier);
            SectionBits.MarkMissing(part, PolylineShapes.ParseBulges(mark.Shape), had);
            List<SectionBit> bits = SectionEntities.Expected(mark, PolylineShapes.Loop(carrier));
            Dictionary<string, ObjectId> alive = Adopt(tr, loose, mark.Self, bits);
            if (part.IsCeiling)
            {
                Func<Vector2, Vector2>? move = SectionShapes.Motion(from, outline);
                AdoptMoved(loose, mark.Self, move, alive);
                AdoptAreas(tr, carrier, mark, source is null ? new List<long>() : SectionEntities.Handles(mark).ToList(), bits, move, alive);
            }

            int body = BodyAt(loose, mark, outline);
            if (body >= 0)
            {
                alive[SectionHoles.Body] = loose[body].Item.ObjectId;
                loose.RemoveAt(body);
            }

            part.Id = Guid.NewGuid().ToString("N");
            SectionEntities.Rescale(part, from, outline);
            return new BitWork(carrier, part, alive);
        }

        /// <summary>Thân cửa chép cùng nét bao này: đúng thế phải đứng; người dùng vừa chép vừa sửa tiếp thì lấy thân nằm trong ô.</summary>
        private static int BodyAt(List<(Entity Item, SectionFollower Mark)> loose, SectionMark mark, List<Vector2> outline)
        {
            int Find(Func<SectionPose, bool> fits) => loose.FindIndex(l => l.Mark.IsBody && l.Mark.Owner == mark.Self && fits(SectionEntities.PoseOf((BlockReference)l.Item)));
            SectionPose? expected = SectionEntities.ExpectedBody(mark, outline)?.Pose;
            int exact = expected is null ? -1 : Find(p => p.IsSameSpot(expected));
            double x0 = outline.Min(p => p.X) - SectionShapes.Tol, x1 = outline.Max(p => p.X) + SectionShapes.Tol, y0 = outline.Min(p => p.Y) - SectionShapes.Tol, y1 = outline.Max(p => p.Y) + SectionShapes.Tol;
            return exact >= 0 ? exact : Find(p => p.Origin.X >= x0 && p.Origin.X <= x1 && p.Origin.Y >= y0 && p.Origin.Y <= y1);
        }

        /// <summary>Nhận những nét chép lẻ nằm đúng chỗ nét của ô này (kèm hatch của chúng).</summary>
        private static Dictionary<string, ObjectId> Adopt(Transaction tr, List<(Entity Item, SectionFollower Mark)> loose, long owner, IEnumerable<SectionBit> bits)
        {
            var alive = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
            foreach (SectionBit bit in bits)
            {
                int at = loose.FindIndex(l => l.Mark.Side == bit.Key && l.Mark.Owner == owner && l.Item is Polyline line && SectionShapes.Same(bit.Points, PolylineShapes.Vertices(line)));
                if (at < 0)
                {
                    continue;
                }

                alive[bit.Key] = loose[at].Item.ObjectId;
                if (LinkedHatch(tr, (Polyline)loose[at].Item) is Hatch hatch)
                {
                    alive[bit.Key + SectionHoles.HatchSuffix] = hatch.ObjectId;
                }

                loose.RemoveAt(at);
            }

            return alive;
        }

        /// <summary>Trần hình tự do: dây LED chép nguyên khối cùng nét bao cũng là của bản chép.</summary>
        /// <param name="move">Từ chỗ trần gốc sang chỗ bản chép; null = bản chép đã đổi dáng.</param>
        private static void AdoptMoved(List<(Entity Item, SectionFollower Mark)> loose, long owner, Func<Vector2, Vector2>? move, Dictionary<string, ObjectId> alive)
        {
            for (int i = loose.Count - 1; i >= 0 && move != null; i--)
            {
                (Entity item, SectionFollower mark) = loose[i];
                if (mark.Owner == owner && !alive.ContainsKey(mark.Side) && item is Polyline line && SectionShapes.Same(PolylineShapes.Parse(mark.Shape).Select(move).ToList(), PolylineShapes.Vertices(line)))
                {
                    alive[mark.Side] = item.ObjectId;
                    loose.RemoveAt(i);
                }
            }
        }

        /// <summary>Mảng hatch đứng riêng (ty treo) chép theo trần: AutoCAD không báo hatch vừa chép → tìm trong cùng bản vẽ mảng còn dấu của trần gốc mà đang đứng đúng chỗ của bản chép.</summary>
        /// <param name="taken">Mảng của chính trần gốc.</param>
        private static void AdoptAreas(Transaction tr, Polyline carrier, SectionMark mark, List<long> taken, List<SectionBit> bits, Func<Vector2, Vector2>? move, Dictionary<string, ObjectId> alive)
        {
            if (!mark.Layers.Exists(l => l.Side.StartsWith(SectionCeilings.Hanger + ".", StringComparison.Ordinal)))
            {
                return;
            }

            bool Stands(SectionFollower follower, List<Vector2> ring) => SectionShapes.SameCorners(bits.Find(b => b.Key == follower.Side)?.Points, ring)
                || (move != null && SectionShapes.SameCorners(PolylineShapes.Parse(follower.Shape).Select(move).ToList(), ring));
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(carrier.OwnerId, OpenMode.ForRead))
            {
                if (!id.IsErased && id.ObjectClass.IsDerivedFrom(HatchClass) && tr.GetObject(id, OpenMode.ForRead) is Hatch hatch && !taken.Contains(hatch.Handle.Value)
                    && SectionEntities.ReadFollower(hatch) is SectionFollower follower && follower.Owner == mark.Self && !alive.ContainsKey(follower.Side)
                    && Stands(follower, SectionEntities.RingOf(hatch)))
                {
                    alive[follower.Side] = id;
                }
            }
        }

        private static BitWork RestoredBits(SectionWriter writer, Transaction tr, Database db, Polyline carrier, SectionMark mark, SectionPart part)
        {
            EditSync.ForgetRestored(db, carrier.Handle.Value);
            if (part.IsCeiling)
            {
                UneraseBits(tr, db, mark); // khung xương, đèn, ty treo cũ còn nguyên màu, layer người dùng đã đổi
            }

            SectionBits.MarkMissing(part, PolylineShapes.ParseBulges(mark.Shape), mark.Layers.Select(l => l.Side).ToList());
            return new BitWork(carrier, part, writer.Alive(carrier, mark)) { Adapt = false };
        }

        /// <summary>
        /// Trần vừa sửa: kéo một mép, một tấm đứng thì phần còn lại của tấm đi theo; đọc lại số đo, ty treo tới đáy sàn ở chỗ mới. Sửa thành hình khác hẳn (dốc, thêm đỉnh, uốn cong) → giữ nguyên hình của người
        /// dùng, khung xương và ty treo theo hình đó.
        /// </summary>
        private static void Hang(SectionWriter writer, List<BitWork> ceilings)
        {
            SectionSceneReader reader = writer.ReadAround(ceilings.SelectMany(c => c.Outline));
            foreach (BitWork item in ceilings)
            {
                reader.Remove(item.Carrier.ObjectId); // chính nó không phải sàn, tường quanh nó
            }

            foreach (BitWork item in ceilings)
            {
                List<Vector2> outline = item.Outline;
                if (PolylineShapes.HasArc(item.Carrier))
                {
                    SectionCeilingPlacer.Measure(item.Part, PolylineShapes.Loop(item.Carrier), reader.Scene);
                }
                else
                {
                    outline = item.From is null ? outline : SectionCeilings.Follow(item.From, outline, item.Part.Ceiling!.Zoom) ?? outline;
                    SectionCeilingPlacer.Measure(item.Part, outline, reader.Scene);
                }

                writer.Settle(item.Carrier, item.Part, outline, item.Alive, item.From);
            }
        }

        /// <summary>
        /// Tường theo cửa: liền ở chỗ ô vừa rời đi / vừa xóa, hở ở chỗ ô vừa tới. Ô đi cùng tường của nó (dời, chép, lật cả cụm) thì tường đã đúng sẵn, chỉ ghi lại số.
        /// </summary>
        /// <param name="others">Cấu kiện khác cũng bị xóa trong lượt này: người dùng đang dọn cả mảng, không dựng lại bức tường đã bị cửa chiếm hết.</param>
        private static void Reseat(SectionWriter writer, Transaction tr, Database db, List<BitWork> holes, List<(SectionPart Part, List<Vector2> Outline)> gone, bool others)
        {
            SectionSceneReader reader = writer.ReadAround(holes.SelectMany(h => h.Outline.Concat(h.From ?? new List<Vector2>())).Concat(gone.SelectMany(g => g.Outline)));
            SectionWallSet walls = reader.Scene.Walls;
            foreach ((SectionPart part, List<Vector2> outline) in gone)
            {
                if (others)
                {
                    part.Hole!.Bed!.Wall = null;
                }

                walls.Heal(-1, part, outline);
            }

            var keys = new Dictionary<int, BitWork>();
            foreach (BitWork hole in holes)
            {
                int key = reader.KeyOf(hole.Carrier.ObjectId);
                keys[key > 0 ? key : -2 - keys.Count] = hole;
            }

            List<SectionHoleMove> moves = keys.Where(k => !walls.Stands(k.Value.Part, k.Value.Outline))
                .Select(k => new SectionHoleMove(k.Key, k.Value.Part, k.Value.Outline, k.Value.Before, k.Value.From) { Adapt = k.Value.Adapt }).ToList();
            Dictionary<int, SectionHoleChange> moved = walls.Move(moves).ToDictionary(m => m.Key);
            writer.Rebuild(walls, reader.IdOf, db.CurrentSpaceId);
            foreach (KeyValuePair<int, BitWork> item in keys)
            {
                bool changed = moved.TryGetValue(item.Key, out SectionHoleChange? change);
                SectionPart part = changed ? change!.Part : item.Value.Part;
                List<Vector2> outline = changed ? change!.Outline : item.Value.Outline;
                part.Hole!.Sill = SectionPlacer.SillOf(part, outline, reader.Scene) ?? part.Hole.Sill;
                writer.Settle(item.Value.Carrier, part, outline, item.Value.Alive);
            }
        }

        /// <summary>Nét bao bị xóa: xóa hatch + lớp phụ, hoặc trả chúng thành nét thường.</summary>
        private static bool Removed(Transaction tr, Database db, Polyline carrier, SectionMark mark, bool erase)
        {
            var followers = new List<(ObjectId Id, bool Ours)>();
            foreach (long handle in SectionEntities.Handles(mark))
            {
                if (SectionEntities.TryOpen(tr, db, handle, out DBObject? obj) && SectionEntities.ReadFollower(obj)?.Owner == mark.Self)
                {
                    followers.Add((obj!.ObjectId, SectionEntities.Belongs(tr, carrier, mark, obj) != null)); // hỏi hết trước khi xóa: hatch lanh tô phải còn nét của nó
                }
            }

            foreach ((ObjectId id, bool ours) in followers)
            {
                var entity = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (erase && ours)
                {
                    entity.Erase();
                }
                else
                {
                    SectionEntities.Release(tr, entity);
                }
            }

            return followers.Count > 0;
        }

        private static void ReleaseAll(Transaction tr, Polyline carrier, SectionMark mark)
        {
            foreach ((ObjectId id, SectionFollower _) in SectionEntities.Followers(tr, carrier, mark))
            {
                SectionEntities.Release(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true));
            }

            SectionEntities.Release(tr, carrier);
        }

        private static void Followed(SectionWriter writer, Transaction tr, Polyline carrier, SectionMark mark, SectionPart part, Action<SectionPart>? retype)
        {
            var next = new SectionMark { Id = part.Id, Kind = part.Kind };
            Dictionary<string, ObjectId> alive = writer.Alive(carrier, mark);
            bool straight = !PolylineShapes.HasArc(carrier);
            List<Vector2> outline = PolylineShapes.Vertices(carrier);
            bool sameEdges = PolylineShapes.Parse(mark.Shape).Count == outline.Count; // số cạnh đổi thì tên "right.3" không còn trỏ đúng cạnh
            var layers = new List<SectionLayer>();
            foreach (KeyValuePair<string, ObjectId> follower in alive)
            {
                if (follower.Key == SectionEntities.HatchSide)
                {
                    next.Hatch = follower.Value.Handle.Value;
                    continue;
                }

                if (Follow(writer, tr, carrier, part, outline, follower.Key, follower.Value, straight, sameEdges) is SectionLayer layer)
                {
                    layers.Add(layer);
                    next.Layers.Add((layer.Key, follower.Value.Handle.Value));
                }
            }

            part.Layers = layers;
            Trim(part, next, mark);
            if (SectionWriter.Read(carrier, part))
            {
                retype?.Invoke(part);
            }

            writer.Save(carrier, part, next);
        }

        /// <summary>Một lớp phụ sau khi nét bao đổi: tool vẽ và chưa ai đụng → đưa theo; đã đi cùng nét bao / đã sửa mà còn áp mặt → đọc lại số đo; khác nữa → nét thường, null.</summary>
        private static SectionLayer? Follow(SectionWriter writer, Transaction tr, Polyline carrier, SectionPart part, List<Vector2> outline, string key, ObjectId id, bool straight, bool sameEdges)
        {
            var layer = (Polyline)tr.GetObject(id, OpenMode.ForRead);
            bool untouched = SectionEntities.ReadFollower(layer)?.Shape == PolylineShapes.Of(layer);
            SectionLayer? own = part.Layers.Find(l => l.Key == key);
            SectionLayer? Moved()
            {
                if (!straight || !untouched || own is null || !(SectionShapes.Layer(part.Kind, outline, own) is List<Vector2> points))
                {
                    return null;
                }

                writer.MoveLayer(id, carrier, key, points);
                return own;
            }

            SectionLayer? Attached()
            {
                if (!straight || !(SectionShapes.AttachedLayer(part.Kind, outline, SectionSides.Of(key), PolylineShapes.Vertices(layer)) is SectionLayer found))
                {
                    return null;
                }

                found.Thickness = SectionWriter.Round(found.Thickness);
                if (!untouched || found.Key != key)
                {
                    SectionEntities.WriteFollower(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true), carrier.Handle.Value, found.Key);
                }

                return found;
            }

            SectionLayer? result = sameEdges ? Moved() ?? Attached() : Attached() ?? Moved();
            if (result is null)
            {
                SectionEntities.Release(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true));
            }

            return result;
        }

        private static void Copied(SectionWriter writer, Transaction tr, Database db, Polyline carrier, SectionMark mark, SectionPart part,
            List<(Entity Item, SectionFollower Mark)> loose, Action<SectionPart>? retype)
        {
            Polyline? source = SourceOf(tr, db, mark.Self, mark.Id);
            Dictionary<string, ObjectId>? sourceAlive = source is null ? null : writer.Alive(source, mark);
            part.Id = Guid.NewGuid().ToString("N");
            var next = new SectionMark { Id = part.Id, Kind = part.Kind };
            var space = (BlockTableRecord)tr.GetObject(carrier.OwnerId, OpenMode.ForWrite);
            long self = carrier.Handle.Value;
            bool added = false;
            if (LinkedHatch(tr, carrier) is Hatch hatch)
            {
                SectionEntities.WriteFollower(tr, (Entity)tr.GetObject(hatch.ObjectId, OpenMode.ForWrite, false, true), self, SectionEntities.HatchSide);
                next.Hatch = hatch.Handle.Value;
            }
            else if (mark.Hatch != 0 && (sourceAlive is null || sourceAlive.ContainsKey(SectionEntities.HatchSide)))
            {
                next.Hatch = writer.AddHatch(space, carrier, part); // chỉ chép nét bao: bản chép vẫn đủ hatch
                added = true;
            }

            bool straight = !PolylineShapes.HasArc(carrier);
            List<Vector2> outline = PolylineShapes.Vertices(carrier);
            var layers = new List<SectionLayer>();
            foreach ((string key, long _) in mark.Layers)
            {
                SectionLayer? layer = null;
                int at = straight ? loose.FindIndex(l => l.Mark.Side == key && l.Mark.Owner == mark.Self && l.Item is Polyline own
                    && (layer = SectionShapes.AttachedLayer(part.Kind, outline, SectionSides.Of(key), PolylineShapes.Vertices(own))) != null) : -1;
                if (at >= 0)
                {
                    Entity line = loose[at].Item;
                    loose.RemoveAt(at);
                    layer!.Thickness = SectionWriter.Round(layer.Thickness);
                    SectionEntities.WriteFollower(tr, (Entity)tr.GetObject(line.ObjectId, OpenMode.ForWrite, false, true), self, layer.Key);
                    next.Layers.Add((layer.Key, line.Handle.Value));
                    layers.Add(layer);
                }
                else if (straight && (sourceAlive is null || sourceAlive.ContainsKey(key)) && part.Layers.Find(l => l.Key == key) is SectionLayer own
                    && SectionShapes.Layer(part.Kind, outline, own) is List<Vector2> points)
                {
                    next.Layers.Add((key, writer.AddLayer(space, carrier, key, points)));
                    layers.Add(own);
                    added = true;
                }
            }

            part.Layers = layers;
            Trim(part, next, mark);
            if (SectionWriter.Read(carrier, part))
            {
                retype?.Invoke(part);
            }

            writer.Save(carrier, part, next);
            if (added)
            {
                writer.Order(space, carrier, part, next);
            }
        }

        /// <summary>OOPS đưa nét bao về, hatch / vữa tool xóa theo thì vẽ lại.</summary>
        private static void Restored(SectionWriter writer, Transaction tr, Polyline carrier, SectionMark mark, SectionPart part)
        {
            var next = new SectionMark { Id = part.Id, Kind = part.Kind };
            Dictionary<string, ObjectId> alive = writer.Alive(carrier, mark);
            var space = (BlockTableRecord)tr.GetObject(carrier.OwnerId, OpenMode.ForWrite);
            next.Hatch = alive.TryGetValue(SectionEntities.HatchSide, out ObjectId hatch) ? hatch.Handle.Value : mark.Hatch != 0 ? writer.AddHatch(space, carrier, part) : 0;
            List<Vector2> outline = PolylineShapes.Vertices(carrier);
            foreach ((string key, long _) in mark.Layers)
            {
                if (alive.TryGetValue(key, out ObjectId layer))
                {
                    next.Layers.Add((key, layer.Handle.Value));
                }
                else if (part.Layers.Find(l => l.Key == key) is SectionLayer own && SectionShapes.Layer(part.Kind, outline, own) is List<Vector2> points)
                {
                    next.Layers.Add((key, writer.AddLayer(space, carrier, key, points)));
                }
            }

            writer.Save(carrier, part, next);
            writer.Order(space, carrier, part, next);
        }

        /// <summary>Lớp / hatch không còn trên bản vẽ → bỏ khỏi dữ liệu (người dùng đã xóa hoặc đã sửa tay).</summary>
        private static void Trim(SectionPart part, SectionMark next, SectionMark before)
        {
            part.Layers.RemoveAll(l => !next.Layers.Exists(n => n.Side == l.Key));
            if (next.Hatch == 0 && before.Hatch != 0)
            {
                part.MaterialId = string.Empty;
            }
        }

        /// <summary>Cấu kiện gốc của một bản chép; đã mất (cắt dán, bản vẽ khác) → null.</summary>
        private static Polyline? SourceOf(Transaction tr, Database db, long handle, string id) =>
            SectionEntities.TryOpen(tr, db, handle, out DBObject? found) && found is Polyline origin && SectionEntities.ReadMark(origin)?.Id == id ? origin : null;

        /// <summary>Hatch liên kết với polyline (kể cả hatch chép theo — AutoCAD nối lại liên kết cho bản chép).</summary>
        private static Hatch? LinkedHatch(Transaction tr, Polyline carrier)
        {
            using (ObjectIdCollection reactors = carrier.GetPersistentReactorIds())
            {
                foreach (ObjectId id in reactors)
                {
                    if (!id.IsNull && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Hatch hatch && SectionEntities.ReadFollower(hatch) != null)
                    {
                        return hatch;
                    }
                }
            }

            return null;
        }

        /// <summary>Lớp phụ, thân cửa vừa chép (dấu còn trỏ về cấu kiện gốc nhưng gốc không liệt kê nó).</summary>
        private static List<(Entity Item, SectionFollower Mark)> Loose(Transaction tr, Database db, ICollection<long> scope)
        {
            var result = new List<(Entity, SectionFollower)>();
            foreach (long handle in scope.OrderBy(h => h))
            {
                if (Open(tr, db, handle) is Entity item && !item.IsErased && InSpace(tr, db, item) && IsOrphan(tr, db, item))
                {
                    result.Add((item, SectionEntities.ReadFollower(item)!));
                }
            }

            return result;
        }

        /// <summary>LINE / ARC còn dính dấu của polyline vừa EXPLODE (AutoCAD chép XData sang từng mảnh).</summary>
        private static bool IsDebris(DBObject? obj) =>
            obj is Curve && !(obj is Polyline) && (SectionEntities.ReadMark(obj) != null || SectionEntities.ReadFollower(obj) != null);

        private static bool IsOrphan(Transaction tr, Database db, DBObject obj)
        {
            if (!(obj is Polyline || obj is BlockReference) || !(SectionEntities.ReadFollower(obj) is SectionFollower follower))
            {
                return false;
            }

            if (!db.TryGetObjectId(new Handle(follower.Owner), out ObjectId ownerId) || ownerId.IsNull)
            {
                return true; // dán từ bản vẽ khác
            }

            SectionMark? owner = SectionEntities.ReadMark(tr.GetObject(ownerId, OpenMode.ForRead, true));
            long handle = obj.Handle.Value;
            return owner is null || owner.Self != follower.Owner || !SectionEntities.Handles(owner).Contains(handle);
        }

        private static bool Follows(Transaction tr, Database db, long handle, long owner) =>
            SectionEntities.TryOpen(tr, db, handle, out DBObject? obj) && SectionEntities.ReadFollower(obj)?.Owner == owner;

        private static ObjectId IdOf(Database db, long handle) => handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) ? id : ObjectId.Null;

        /// <summary>Mở đọc, kể cả đối tượng đã xóa.</summary>
        private static DBObject? Open(Transaction tr, Database db, long handle)
        {
            try
            {
                ObjectId id = IdOf(db, handle);
                return id.IsNull ? null : tr.GetObject(id, OpenMode.ForRead, true);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // đã bị dọn khỏi bản vẽ
            }
        }

        /// <summary>Nằm ở Model / Layout hoặc trong block đang mở sửa — bản chép nằm trong định nghĩa block khác thì không đụng.</summary>
        private static bool InSpace(Transaction tr, Database db, DBObject obj) =>
            obj.OwnerId == db.CurrentSpaceId || (tr.GetObject(obj.OwnerId, OpenMode.ForRead) is BlockTableRecord owner && owner.IsLayout);
    }
}
