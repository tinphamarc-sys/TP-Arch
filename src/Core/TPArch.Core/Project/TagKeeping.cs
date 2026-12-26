using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>Chỗ của một tag trên bản vẽ: điểm chèn + góc chữ, toạ độ thật.</summary>
    public readonly struct TagPose
    {
        public TagPose(Vector2 at, double rotation)
        {
            At = at;
            Rotation = rotation;
        }

        public Vector2 At { get; }

        /// <summary>Radian.</summary>
        public double Rotation { get; }

        /// <summary>Cùng một chỗ (lệch dưới 1 mm và 0,06° thì mắt không thấy).</summary>
        public bool IsAt(TagPose other) =>
            At.DistanceTo(other.At) <= TagKeeper.Near && Math.Abs(Math.IEEERemainder(Rotation - other.Rotation, 2 * Math.PI)) <= 1e-3;
    }

    /// <summary>
    /// Sổ của một tag trong bộ tag: tag bám đoạn tường / ô cửa nào, đoạn đó nằm ở đâu và tool đặt tag ở đâu lần ⟳ trước. Nhờ đó lần ⟳ sau biết người dùng đã dời, xoay, xóa tag nào
    /// (AGENTS mục 29, 37: chỗ người dùng đặt thì giữ) và tường đã đi đâu để đưa tag theo. Toạ độ thật.
    /// </summary>
    [DataContract]
    public sealed class TagRecord
    {
        [DataMember(Name = "h", Order = 1)]
        public long Handle { get; set; }

        /// <summary><see cref="TagPlacement.SourceId"/> của đoạn đang bám.</summary>
        [DataMember(Name = "src", Order = 2)]
        public string SourceId { get; set; } = string.Empty;

        /// <summary><see cref="TagSegment.Count"/> lúc ghi; 0 = không biết (bộ tag ghi trước khi có sổ này).</summary>
        [DataMember(Name = "n", Order = 3, EmitDefaultValue = false)]
        public int Count { get; set; }

        [DataMember(Name = "ax", Order = 4, EmitDefaultValue = false)]
        public double StartX { get; set; }

        [DataMember(Name = "ay", Order = 5, EmitDefaultValue = false)]
        public double StartY { get; set; }

        [DataMember(Name = "bx", Order = 6, EmitDefaultValue = false)]
        public double EndX { get; set; }

        [DataMember(Name = "by", Order = 7, EmitDefaultValue = false)]
        public double EndY { get; set; }

        [DataMember(Name = "t", Order = 8, EmitDefaultValue = false)]
        public double Thickness { get; set; }

        [DataMember(Name = "x", Order = 9)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 10)]
        public double Y { get; set; }

        [DataMember(Name = "r", Order = 11, EmitDefaultValue = false)]
        public double Rotation { get; set; }

        [DataMember(Name = "ox", Order = 12)]
        public double AutoX { get; set; }

        [DataMember(Name = "oy", Order = 13)]
        public double AutoY { get; set; }

        [DataMember(Name = "or", Order = 14, EmitDefaultValue = false)]
        public double AutoRotation { get; set; }

        /// <summary>Người dùng đã tự đặt chỗ: tường đi đâu tag đi theo đó, giữ đúng chỗ so với tường, không về chỗ tự động nữa.</summary>
        [DataMember(Name = "hand", Order = 15, EmitDefaultValue = false)]
        public bool Hand { get; set; }

        /// <summary>Người dùng đã xóa tag này: không vẽ lại cho tới khi bấm nút tag lần nữa.</summary>
        [DataMember(Name = "hidden", Order = 16, EmitDefaultValue = false)]
        public bool Hidden { get; set; }

        /// <summary>Tag người dùng chép thêm cho mặt tường đã có tag: đứng cạnh tag tự động, không thay nó.</summary>
        [DataMember(Name = "extra", Order = 17, EmitDefaultValue = false)]
        public bool Extra { get; set; }

        /// <summary>Chữ người dùng (hoặc đối tác) đã tự gõ: tên thuộc tính → chữ. Thuộc tính khác vẫn theo tường.</summary>
        [DataMember(Name = "texts", Order = 18, EmitDefaultValue = false)]
        public Dictionary<string, string>? Texts { get; set; }

        /// <summary>Chỗ tag đứng lúc tool ghi lần trước.</summary>
        public TagPose Pose
        {
            get => new TagPose(new Vector2(X, Y), Rotation);
            set => (X, Y, Rotation) = (value.At.X, value.At.Y, value.Rotation);
        }

        /// <summary>Chỗ tự động lúc tool ghi lần trước.</summary>
        public TagPose Auto
        {
            get => new TagPose(new Vector2(AutoX, AutoY), AutoRotation);
            set => (AutoX, AutoY, AutoRotation) = (value.At.X, value.At.Y, value.Rotation);
        }

        public Vector2 Start => new Vector2(StartX, StartY);

        public Vector2 End => new Vector2(EndX, EndY);

        /// <summary>
        /// Sổ vừa chép theo mặt bằng (<see cref="Carry"/>), chưa nhận tag của mình: <see cref="Handle"/> còn là tag gốc, thuộc bộ kia.
        /// </summary>
        public bool IsCarried => SourceId == Carried;

        private const string Carried = ":";

        /// <summary>Có ghi đoạn tường nó bám.</summary>
        public bool IsBound => Start.DistanceTo(End) > TagKeeper.Near;

        public void Bind(TagSegment segment)
        {
            SourceId = segment.SourceId;
            Count = segment.Count;
            (StartX, StartY) = (segment.Start.X, segment.Start.Y);
            (EndX, EndY) = (segment.End.X, segment.End.Y);
            Thickness = segment.Thickness;
        }

        /// <summary>
        /// Sổ của bản chép (cả mặt bằng vừa chép sang chỗ khác theo <paramref name="map"/>): tường chép mang mã mới nên bỏ mã tường, lần ⟳ sau tìm lại tường theo chỗ đứng, tìm tag chép theo
        /// <see cref="Handle"/> của tag gốc.
        /// </summary>
        public void Carry(PlanarMap map)
        {
            TagPose Moved(TagPose p) => new TagPose(map.Apply(p.At), map.Mirrored ? AnnotationRules.Readable(map.Angle(p.Rotation)) : map.Angle(p.Rotation));
            (Vector2 start, Vector2 end) = (map.Apply(Start), map.Apply(End));
            (StartX, StartY, EndX, EndY) = (start.X, start.Y, end.X, end.Y);
            (Pose, Auto) = (Moved(Pose), Moved(Auto));
            SourceId = Carried;
        }

        public string? TextFor(string tag) => Texts is null ? null : Texts.FirstOrDefault(p => string.Equals(p.Key, tag, StringComparison.OrdinalIgnoreCase)).Value;

        /// <summary>Ghi chữ người dùng tự gõ; null = bỏ, thuộc tính lại theo tường.</summary>
        public void SetText(string tag, string? text)
        {
            foreach (string key in (Texts?.Keys.Where(k => string.Equals(k, tag, StringComparison.OrdinalIgnoreCase)) ?? Enumerable.Empty<string>()).ToList())
            {
                Texts!.Remove(key);
            }

            if (text != null)
            {
                (Texts ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))[tag] = text;
            }

            if (Texts?.Count == 0)
            {
                Texts = null;
            }
        }

        /// <summary>Chữ người dùng vừa gõ trên tag: <paramref name="now"/> khác chữ tool ghi lần trước (<paramref name="written"/>).</summary>
        public void ReadTexts(IReadOnlyDictionary<string, string> written, IReadOnlyDictionary<string, string> now)
        {
            foreach (KeyValuePair<string, string> text in now)
            {
                if (written.TryGetValue(text.Key, out string? before) && before != text.Value)
                {
                    SetText(text.Key, text.Value);
                }
            }
        }

        /// <summary>Nội dung thật của các dòng: chữ người dùng gõ thay chữ tính từ tường. Gõ đúng chữ của tường thì dòng đó lại theo tường.</summary>
        public List<TagRowContent> Rows(IEnumerable<TagRowContent> automatic)
        {
            List<TagRowContent> rows = automatic.ToList();
            rows.Where(r => TextFor(r.Tag) == r.Text).ToList().ForEach(r => SetText(r.Tag, null));
            return rows.Select(r => TextFor(r.Tag) is string own ? new TagRowContent(own, r.Scale, r.Tag, r.Prompt) : r).ToList();
        }

        public TagRecord Clone()
        {
            var copy = (TagRecord)MemberwiseClone();
            copy.Texts = Texts is null ? null : new Dictionary<string, string>(Texts, StringComparer.OrdinalIgnoreCase);
            return copy;
        }
    }

    /// <summary>Đoạn tường hoặc ô cửa mà một tag bám: đường giữa bề dày theo chiều vẽ (tường cong: tiếp tuyến giữa cung, dài bằng cung), toạ độ thật.</summary>
    public sealed class TagSegment
    {
        public TagSegment(string sourceId, int count, Vector2 start, Vector2 end, double thickness, Wall wall, WallOpening? opening = null)
        {
            SourceId = sourceId ?? string.Empty;
            Count = count;
            Start = start;
            End = end;
            Thickness = thickness;
            Wall = wall ?? throw new ArgumentNullException(nameof(wall));
            Opening = opening;
        }

        /// <summary><see cref="TagPlacement.SourceId"/>.</summary>
        public string SourceId { get; }

        /// <summary>Số đoạn của tường: đổi số này thì số thứ tự trong <see cref="SourceId"/> không còn tin được.</summary>
        public int Count { get; }

        public Vector2 Start { get; }

        public Vector2 End { get; }

        public double Thickness { get; }

        public Wall Wall { get; }

        public WallOpening? Opening { get; }

        public double Length => Start.DistanceTo(End);

        /// <summary>Đoạn này khi hệ toạ độ của nó đặt tại <paramref name="origin"/>, xoay <paramref name="angle"/>.</summary>
        public TagSegment Placed(Vector2 origin, double angle)
        {
            Vector2 World(Vector2 p) => AnnotationRules.ToWorld(new TagPlacement { At = p }, origin, angle).At;
            return new TagSegment(SourceId, Count, World(Start), World(End), Thickness, Wall, Opening);
        }
    }

    /// <summary>Một chỗ cần tag: mặt tường liền hoặc ô cửa, kèm chỗ tự động (toạ độ thật).</summary>
    public sealed class TagFace
    {
        public TagFace(TagPose auto, IReadOnlyList<TagSegment> segments, TagSegment main)
        {
            Auto = auto;
            Segments = segments ?? throw new ArgumentNullException(nameof(segments));
            Main = main ?? throw new ArgumentNullException(nameof(main));
        }

        public TagPose Auto { get; }

        public IReadOnlyList<TagSegment> Segments { get; }

        /// <summary>Đoạn mà chỗ tự động nằm trên đó.</summary>
        public TagSegment Main { get; }

        public TagFace Placed(Vector2 origin, double angle)
        {
            (Vector2 at, double rotation) = AnnotationRules.ToWorld(new TagPlacement { At = Auto.At, Rotation = Auto.Rotation }, origin, angle);
            List<TagSegment> placed = Segments.Select(s => s.Placed(origin, angle)).ToList();
            return new TagFace(new TagPose(at, rotation), placed, placed[Segments.ToList().IndexOf(Main)]);
        }
    }

    /// <summary>Tag nằm ngoài sổ của bộ đang xét: người dùng chép, dán, hoặc của bộ khác.</summary>
    public sealed class TagStray
    {
        public TagStray(long handle, TagPose pose, string? sourceId, long original, bool owned = false)
        {
            Handle = handle;
            Pose = pose;
            SourceId = sourceId ?? string.Empty;
            Original = original;
            Owned = owned;
        }

        public long Handle { get; }

        public TagPose Pose { get; }

        public string SourceId { get; }

        /// <summary>Handle tool đã ghi lên nó; khác <see cref="Handle"/> = bản chép của tag đó.</summary>
        public long Original { get; }

        public bool IsCopy => Original != Handle;

        /// <summary>Còn nằm trong sổ của bộ khác: chỉ nhận khi tường của nó đã sang mặt bằng này.</summary>
        public bool Owned { get; }
    }

    /// <summary>Một tag phải có trên bản vẽ sau lượt này.</summary>
    public sealed class TagKept
    {
        internal TagKept(TagRecord record, TagSegment segment, TagFace? face, bool moves, bool adopted)
        {
            Record = record;
            Segment = segment;
            Face = face;
            Moves = moves;
            Adopted = adopted;
        }

        /// <summary>Sổ mới của tag; <see cref="TagRecord.Handle"/> = 0: tag chưa vẽ.</summary>
        public TagRecord Record { get; }

        public TagSegment Segment { get; }

        /// <summary>null = tường của nó không nằm trong mặt bằng này (người dùng đã kéo tường ra ngoài).</summary>
        public TagFace? Face { get; }

        /// <summary>Tag đang có phải dời tới <see cref="TagRecord.Pose"/>.</summary>
        public bool Moves { get; }

        /// <summary>Tag lạ (bản chép) vừa nhận vào bộ.</summary>
        public bool Adopted { get; }
    }

    public sealed class TagKeepResult
    {
        public List<TagKept> Shown { get; } = new List<TagKept>();

        /// <summary>Sổ của các tag người dùng đã xóa.</summary>
        public List<TagRecord> Hidden { get; } = new List<TagRecord>();

        /// <summary>Handle tag phải xóa: tường / cửa của nó không còn, hoặc mặt tường đã có tag khác.</summary>
        public List<long> Erase { get; } = new List<long>();
    }

    /// <summary>
    /// ⟳ bộ tag mà không xóa đi vẽ lại (spec tags-v2 "Sửa tay"): tag nào người dùng đã dời, xoay thì ở yên chỗ đó và đi theo tường; đã xóa thì thôi vẽ; chưa ai đụng tới thì theo chỗ tự
    /// động như trước. Thuần, test <c>TagKeepingTests</c>.
    /// </summary>
    public static class TagKeeper
    {
        /// <summary>Lệch dưới chừng này (mm) = không lệch.</summary>
        public const double Near = 1;

        /// <summary>Tag lạ cách mặt tường tới chừng này lần khoảng cách tự động thì vẫn coi là tag của mặt tường đó.</summary>
        private const double Reachable = 3;

        /// <param name="records">Sổ lần trước của bộ.</param>
        /// <param name="now">Tag của bộ còn trên bản vẽ: handle → chỗ đang đứng.</param>
        /// <param name="faces">Các mặt cần tag của mặt bằng này.</param>
        /// <param name="others">Đoạn của tường ngoài mặt bằng này (tường người dùng vừa kéo ra xa).</param>
        /// <param name="strays">Tag lạ trên bản vẽ.</param>
        /// <param name="again">Người dùng vừa bấm nút tag: tag đã xóa hiện lại.</param>
        /// <param name="lost">Bộ của bản cũ thiếu chừng này tag (<see cref="AnnotationSet.OpenRecords"/>): mặt tường không có tag chính là chỗ người dùng đã xóa.</param>
        public static TagKeepResult Keep(IEnumerable<TagRecord> records, IReadOnlyDictionary<long, TagPose> now, IReadOnlyList<TagFace> faces, IReadOnlyList<TagSegment>? others = null,
            IEnumerable<TagStray>? strays = null, bool again = false, int lost = 0)
        {
            var result = new TagKeepResult();
            Dictionary<TagSegment, TagFace> faceOf = faces.SelectMany(f => f.Segments.Select(s => (Segment: s, Face: f))).ToDictionary(x => x.Segment, x => x.Face);
            var segments = new SegmentIndex(faceOf.Keys.Concat(others ?? Array.Empty<TagSegment>()));
            List<TagStray> loose = strays?.ToList() ?? new List<TagStray>();
            var kept = new List<TagKept>();
            foreach (TagRecord old in records)
            {
                TagPose at = default;
                bool alive = !old.IsCarried && now.TryGetValue(old.Handle, out at);
                if (!(Match(old, segments) is TagSegment segment))
                {
                    if (alive)
                    {
                        result.Erase.Add(old.Handle);
                    }

                    continue;
                }

                TagRecord record = old.Clone();
                TagPose follow = Follow(old, segment);
                bool adopted = false;
                if (!alive && loose.Where(s => s.IsCopy && s.Original == old.Handle && IsBeside(old, segment, s.Pose)).OrderBy(s => s.Pose.At.DistanceTo(follow.At)).FirstOrDefault() is TagStray moved)
                {
                    // Cắt rồi dán, chép rồi xóa bản gốc: vẫn là tag đó.
                    loose.Remove(moved);
                    record.Handle = moved.Handle;
                    (alive, at, adopted) = (true, moved.Pose, true);
                }

                TagFace? face = faceOf.TryGetValue(segment, out TagFace? found) ? found : null;
                if (!alive)
                {
                    if (again)
                    {
                        continue; // mặt tường này coi như chưa có tag
                    }

                    record.Hidden = true;
                    record.Pose = old.IsBound || face is null ? follow : face.Auto;
                }
                else
                {
                    record.Hidden = false;
                    TagPose pose;
                    if (at.IsAt(old.Pose))
                    {
                        pose = old.Hand || face is null ? follow : face.Auto.IsAt(old.Auto) ? at : face.Auto;
                    }
                    else
                    {
                        pose = at;
                        record.Hand |= !at.IsAt(follow); // đi đúng cùng tường thì vẫn là tag tự động
                    }

                    record.Pose = pose.IsAt(at) ? at : pose;
                    record.Hand &= record.Extra || face is null || !record.Pose.IsAt(face.Auto); // đang đứng đúng chỗ tự động thì là tag tự động
                }

                record.Auto = face?.Auto ?? record.Pose;
                record.Bind(segment);
                kept.Add(new TagKept(record, segment, face, alive && !record.Pose.IsAt(at), adopted));
            }

            // Hai mặt tường vừa nối thành một: một tag tự động là đủ; đã có tag người dùng tự đặt chỗ thì không cần tag tự động nữa.
            foreach (IGrouping<TagFace, TagKept> group in kept.Where(k => k.Face != null && !k.Record.Hidden).GroupBy(k => k.Face!).ToList())
            {
                IEnumerable<TagKept> automatic = group.Where(k => !k.Record.Hand).OrderBy(k => ReferenceEquals(k.Segment, group.Key.Main) ? 0 : 1)
                    .ThenBy(k => k.Record.Pose.At.DistanceTo(group.Key.Auto.At));
                foreach (TagKept extra in automatic.Skip(group.Any(k => k.Record.Hand && !k.Record.Extra) ? 0 : 1).ToList())
                {
                    result.Erase.Add(extra.Record.Handle);
                    kept.Remove(extra);
                }
            }

            var tagged = new HashSet<TagFace>(kept.Where(k => k.Face != null).Select(k => k.Face!));
            List<TagFace> bare = faces.Where(f => !tagged.Contains(f)).ToList();
            foreach ((TagFace face, TagStray stray) in Pairs(bare, loose))
            {
                TagSegment segment = face.Segments.OrderBy(s => Away(s, stray.Pose.At)).ThenBy(s => ReferenceEquals(s, face.Main) ? 0 : 1).First();
                bool beside = IsBeside(face, stray.Pose);
                var record = new TagRecord { Handle = stray.Handle, Pose = beside ? stray.Pose : face.Auto, Auto = face.Auto, Hand = beside && !stray.Pose.IsAt(face.Auto) };
                record.Bind(segment);
                kept.Add(new TagKept(record, segment, face, !beside && !stray.Pose.IsAt(face.Auto), true));
                bare.Remove(face);
                loose.Remove(stray);
            }

            // Tag người dùng chép thêm cạnh một mặt tường đã có tag (tường dài, nhiều phòng): thêm một tag của tường đó.
            foreach (TagStray stray in loose.Where(s => !s.Owned))
            {
                TagFace? face = faces.Where(f => IsWall(stray.SourceId) == IsWall(f.Main.SourceId) && IsBeside(f, stray.Pose))
                    .OrderBy(f => f.Segments.Min(s => Away(s, stray.Pose.At) - (s.Thickness / 2))).FirstOrDefault();
                if (face != null)
                {
                    TagSegment segment = face.Segments.OrderBy(s => Away(s, stray.Pose.At)).First();
                    var record = new TagRecord { Handle = stray.Handle, Pose = stray.Pose, Auto = face.Auto, Hand = true, Extra = true };
                    record.Bind(segment);
                    kept.Add(new TagKept(record, segment, face, false, true));
                }
            }

            bool hidden = !again && bare.Count <= lost;
            foreach (TagFace face in bare)
            {
                var record = new TagRecord { Pose = face.Auto, Auto = face.Auto, Hidden = hidden };
                record.Bind(face.Main);
                kept.Add(new TagKept(record, face.Main, face, false, false));
            }

            result.Shown.AddRange(kept.Where(k => !k.Record.Hidden));
            result.Hidden.AddRange(kept.Where(k => k.Record.Hidden).Select(k => k.Record));
            return result;
        }

        /// <summary>Mỗi mặt chưa có tag lấy tag lạ gần chỗ tự động nhất: tag không thuộc bộ nào nằm cạnh mặt đó, hoặc tag của bộ khác mang đúng mã tường của nó (tường vừa kéo sang đây).</summary>
        private static List<(TagFace Face, TagStray Stray)> Pairs(IReadOnlyList<TagFace> faces, IReadOnlyList<TagStray> strays)
        {
            var result = new List<(TagFace Face, TagStray Stray)>();
            var pairs = faces.SelectMany(f => strays.Where(s => IsWall(s.SourceId) == IsWall(f.Main.SourceId)
                && (s.Owned ? f.Segments.Any(x => Owner(x.SourceId) == Owner(s.SourceId)) : IsBeside(f, s.Pose))).Select(s => (Face: f, Stray: s)))
                .OrderBy(p => p.Stray.Pose.At.DistanceTo(p.Face.Auto.At));
            var faceDone = new HashSet<TagFace>();
            var strayDone = new HashSet<TagStray>();
            foreach ((TagFace face, TagStray stray) in pairs)
            {
                if (!faceDone.Contains(face) && !strayDone.Contains(stray))
                {
                    faceDone.Add(face);
                    strayDone.Add(stray);
                    result.Add((face, stray));
                }
            }

            return result;
        }

        /// <summary>
        /// Đoạn mà tag đang bám nay ở đâu. Theo thứ tự: cùng tường, đúng đường cũ → cùng tường, cùng số thứ tự, cùng dài, cùng hướng (dời nguyên) → cùng tường, còn đoạn nằm dưới chân tag →
        /// tường khác nằm dưới chân tag, khi tường cũ vừa bị cắt ngay trên đường đó, đổi số cạnh hoặc không còn (BREAK, TÁCH, vẽ lại) → cùng số thứ tự → đoạn gần nhất của tường. null = tường / cửa không còn.
        /// </summary>
        private static TagSegment? Match(TagRecord record, SegmentIndex segments)
        {
            IReadOnlyList<TagSegment> own = segments.Of(Owner(record.SourceId));
            TagSegment? Nearest(IEnumerable<TagSegment> list) => list.OrderBy(s => Away(s, record.Pose.At)).FirstOrDefault();
            if (!IsWall(record.SourceId) || !record.IsBound)
            {
                return own.FirstOrDefault(s => s.SourceId == record.SourceId) ?? Nearest(own);
            }

            TagSegment? same = own.FirstOrDefault(s => s.SourceId == record.SourceId && s.Count == record.Count);
            Vector2 u = (record.End - record.Start).Normalized();
            bool moved = same != null && Math.Abs(same.Length - record.Start.DistanceTo(record.End)) <= Near && (same.End - same.Start).Normalized().Dot(u) > 0.9999;
            return own.FirstOrDefault(s => IsSameLine(record, s))
                ?? (moved ? same : null)
                ?? Nearest(own.Where(s => IsUnder(record, s)))
                ?? (own.Count == 0 || same is null || own.Any(s => IsOnLine(record, s)) ? Nearest(segments.All.Where(s => IsWall(s.SourceId) && IsUnder(record, s))) : null)
                ?? same
                ?? Nearest(own);
        }

        /// <summary>
        /// Tag đi theo tường: cùng chỗ so với đoạn tường nó bám. Đoạn đổi chiều dài: tường còn nằm trên đường cũ thì tag ở yên, không thì đo từ đầu đứng yên, còn lại chia theo tỷ lệ. Khoảng
        /// cách tới MẶT tường giữ nguyên khi tường đổi bề dày.
        /// </summary>
        public static TagPose Follow(TagRecord record, TagSegment to)
        {
            TagPose pose = record.Pose;
            if (!record.IsBound || to.Length <= Near)
            {
                return pose;
            }

            Vector2 a = record.Start, b = record.End, c = to.Start, d = to.End;
            if (a.DistanceTo(d) + b.DistanceTo(c) < a.DistanceTo(c) + b.DistanceTo(d) - Near)
            {
                (c, d) = (d, c); // tường đã đảo chiều vẽ
            }

            double before = a.DistanceTo(b), after = c.DistanceTo(d);
            Vector2 u = (b - a) * (1 / before), v = (d - c) * (1 / after);
            double along = (pose.At - a).Dot(u), away = u.Cross(pose.At - a);
            double? at = null;
            if (Math.Abs(after - before) <= Near)
            {
                at = along;
            }
            else if (IsWall(record.SourceId)) // ô cửa: tag theo tâm cửa
            {
                at = IsOnLine(record, to) ? (a + (u * along) - c).Dot(v) : a.DistanceTo(c) <= Near ? along : b.DistanceTo(d) <= Near ? after - (before - along) : (double?)null;
                at = along >= 0 && along <= before && (at < 0 || at > after) ? null : at; // chân tag rơi ra ngoài tường
            }

            double foot = at ?? (along < 0 ? along : along > before ? after + (along - before) : along * after / before);
            double half = record.Thickness / 2;
            away = Math.Abs(away) > half ? away + (Math.Sign(away) * ((to.Thickness / 2) - half)) : away;
            double turn = Math.IEEERemainder(v.Angle - u.Angle, 2 * Math.PI);
            bool readable = Math.Abs(Math.IEEERemainder(AnnotationRules.Readable(pose.Rotation) - pose.Rotation, 2 * Math.PI)) <= 1e-6;
            double rotation = Math.Abs(turn) <= 1e-6 ? pose.Rotation : readable ? AnnotationRules.Readable(pose.Rotation + turn) : pose.Rotation + turn;
            return new TagPose(c + (v * foot) + (v.PerpendicularLeft() * away), rotation);
        }

        /// <summary>Mã tường, hoặc mã ô cửa (mã nguồn không có số thứ tự đoạn).</summary>
        public static string Owner(string sourceId)
        {
            int split = sourceId.LastIndexOf(':');
            return split < 0 ? sourceId : sourceId.Substring(0, split);
        }

        /// <summary>Mã nguồn "mã tường:đoạn"; không thì là mã ô cửa.</summary>
        public static bool IsWall(string sourceId) => sourceId.IndexOf(':') >= 0;

        private static bool IsSameLine(TagRecord record, TagSegment s) =>
            (record.Start.DistanceTo(s.Start) <= Near && record.End.DistanceTo(s.End) <= Near) || (record.Start.DistanceTo(s.End) <= Near && record.End.DistanceTo(s.Start) <= Near);

        /// <summary>Đoạn nằm trên đường giữa cũ của tường (dài ngắn không kể).</summary>
        private static bool IsOnLine(TagRecord record, TagSegment s)
        {
            Vector2 u = (record.End - record.Start).Normalized();
            return Math.Abs(u.Cross(s.Start - record.Start)) <= Near && Math.Abs(u.Cross(s.End - record.Start)) <= Near;
        }

        /// <summary>Đoạn nằm trên đường cũ, ngay dưới chân tag.</summary>
        private static bool IsUnder(TagRecord record, TagSegment s)
        {
            Vector2 u = (record.End - record.Start).Normalized();
            double foot = Math.Min(Math.Max((record.Pose.At - record.Start).Dot(u), 0), record.Start.DistanceTo(record.End));
            double from = (s.Start - record.Start).Dot(u), to = (s.End - record.Start).Dot(u);
            return IsOnLine(record, s) && foot >= Math.Min(from, to) - Near && foot <= Math.Max(from, to) + Near;
        }

        /// <summary>Khoảng cách từ điểm tới đoạn.</summary>
        private static double Away(TagSegment s, Vector2 point) => s.Length <= Near ? s.Start.DistanceTo(point) : new Segment2(s.Start, s.End).DistanceTo(point);

        private static bool IsBeside(TagFace face, TagPose pose)
        {
            double reach = Math.Max(Away(face.Main, face.Auto.At) - (face.Main.Thickness / 2), Near);
            return face.Segments.Any(s => Away(s, pose.At) - (s.Thickness / 2) <= reach * Reachable);
        }

        /// <summary>Chỗ mới của tag vẫn ở cạnh tường của nó: không xa hơn chừng <see cref="Reachable"/> lần chỗ tự động lúc trước.</summary>
        private static bool IsBeside(TagRecord record, TagSegment segment, TagPose pose)
        {
            double auto = record.IsBound ? new Segment2(record.Start, record.End).DistanceTo(record.Auto.At) - (record.Thickness / 2) : Away(segment, record.Auto.At) - (segment.Thickness / 2);
            return Away(segment, pose.At) - (segment.Thickness / 2) <= Math.Max(auto, Near) * Reachable;
        }

        /// <summary>Đoạn theo mã tường / mã ô cửa: mỗi tag chỉ xét vài đoạn của tường nó, bản vẽ nhiều tường không chậm.</summary>
        private sealed class SegmentIndex
        {
            private readonly Dictionary<string, List<TagSegment>> _byOwner = new Dictionary<string, List<TagSegment>>(StringComparer.Ordinal);

            public SegmentIndex(IEnumerable<TagSegment> segments)
            {
                foreach (TagSegment segment in segments)
                {
                    All.Add(segment);
                    string owner = Owner(segment.SourceId);
                    if (!_byOwner.TryGetValue(owner, out List<TagSegment>? list))
                    {
                        _byOwner[owner] = list = new List<TagSegment>();
                    }

                    list.Add(segment);
                }
            }

            public List<TagSegment> All { get; } = new List<TagSegment>();

            public IReadOnlyList<TagSegment> Of(string owner) => _byOwner.TryGetValue(owner, out List<TagSegment>? list) ? list : (IReadOnlyList<TagSegment>)Array.Empty<TagSegment>();
        }
    }
}
