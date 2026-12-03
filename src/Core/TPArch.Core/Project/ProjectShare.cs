using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Components;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Bộ dữ liệu chung của dự án (spec <c>docs/specs/project/project-share.md</c>, người dùng chốt 6 câu 03/12): mỗi DWG (file tổng, mọi xref) mang đủ một bản các thiết lập dùng
    /// chung (tầng, lưới, ⚙, kiểu…) trong NOD như hiện nay + bản ghi <see cref="ProjectShareStorage.Key"/> này: mã bộ, file chính, dấu + giờ sửa từng mục, file đã lấy bộ. Chỉ là chữ
    /// trong XRecord (mục BẮT BUỘC của spec — file vẫn là file CAD bình thường).
    /// </summary>
    [DataContract]
    public sealed class ProjectShare
    {
        public ProjectShare()
        {
            SetDefaults();
        }

        /// <summary>Mã bộ (GUID) — các file cùng mã là cùng dự án.</summary>
        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Tên file chính (file lập bộ) — hiện khi rê chuột icon Đồng bộ.</summary>
        [DataMember(Name = "mainName", Order = 2)]
        public string MainName { get; set; } = null!;

        /// <summary>Đường dẫn file chính, TƯƠNG ĐỐI so với thư mục file này (rỗng = chính nó / không biết).</summary>
        [DataMember(Name = "mainPath", Order = 3)]
        public string MainPath { get; set; } = null!;

        /// <summary>Dấu + giờ sửa từng mục lúc tool ghi gần nhất.</summary>
        [DataMember(Name = "sections", Order = 4)]
        public List<ShareSection> Sections { get; set; } = null!;

        /// <summary>File đã lấy bộ (đường dẫn tương đối) — mở file này thì đọc các file đó để so (câu 5).</summary>
        [DataMember(Name = "sources", Order = 5)]
        public List<string> Sources { get; set; } = null!;

        public ShareSection? Section(string key) => Sections.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.Ordinal));

        public ProjectShare Clone() => JsonCodec.Deserialize<ProjectShare>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            MainName ??= string.Empty;
            MainPath ??= string.Empty;
            Sections = (Sections ?? new List<ShareSection>()).Where(s => s != null && !string.IsNullOrEmpty(s.Key)).ToList();
            Sources = (Sources ?? new List<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            MainName = string.Empty;
            MainPath = string.Empty;
            Sections = new List<ShareSection>();
            Sources = new List<string>();
        }
    }

    /// <summary>Một mục của bộ: dấu nội dung + giờ sửa (UTC, tick).</summary>
    [DataContract]
    public sealed class ShareSection
    {
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = string.Empty;

        [DataMember(Name = "hash", Order = 2)]
        public string Hash { get; set; } = string.Empty;

        [DataMember(Name = "modified", Order = 3)]
        public long Modified { get; set; }
    }

    public static class ProjectShareStorage
    {
        public const string DataType = "tpa.share";

        public const string Key = "TPA_SHARE";

        public static readonly EnvelopeSerializer<ProjectShare> Serializer = new EnvelopeSerializer<ProjectShare>(DataType, 1);
    }

    /// <summary>Một file tham gia so bộ: bản ghi NOD của bộ + bản ghi <see cref="ProjectShare"/> + giờ dùng cho thay đổi chưa ghi dấu.</summary>
    public sealed class ShareFile
    {
        public ShareFile(string name, string path, ProjectShare? share, IReadOnlyDictionary<string, DataEnvelope> records, DateTime changedUtc)
        {
            Name = name ?? string.Empty;
            Path = path ?? string.Empty;
            Share = share;
            Records = records ?? new Dictionary<string, DataEnvelope>();
            ChangedUtc = changedUtc;
        }

        /// <summary>Tên file hiện cho người dùng.</summary>
        public string Name { get; }

        /// <summary>Đường dẫn đầy đủ (rỗng = bản vẽ chưa lưu).</summary>
        public string Path { get; }

        public ProjectShare? Share { get; }

        public IReadOnlyDictionary<string, DataEnvelope> Records { get; }

        /// <summary>Giờ của thay đổi chưa ghi dấu: đang sửa chưa lưu = bây giờ; còn lại = giờ lưu file.</summary>
        public DateTime ChangedUtc { get; }
    }

    /// <summary>Một mục lấy từ file khác.</summary>
    public sealed class ShareTake
    {
        public ShareTake(string section, ShareFile from, string hash, long modified, IReadOnlyList<string> lines)
        {
            Section = section;
            From = from;
            Hash = hash;
            Modified = modified;
            Lines = lines;
        }

        public string Section { get; }

        public ShareFile From { get; }

        public string Hash { get; }

        public long Modified { get; }

        /// <summary>Dòng mô tả cho người dùng ("Tầng 3: cos 7200 → 7500").</summary>
        public IReadOnlyList<string> Lines { get; }
    }

    /// <summary>Kết quả so bộ: mục lấy ngầm (không đổi bản vẽ) + mục chờ bấm (đổi bản vẽ — câu 2, 3).</summary>
    public sealed class SharePlan
    {
        public List<ShareTake> Quiet { get; } = new List<ShareTake>();

        public List<ShareTake> Pending { get; } = new List<ShareTake>();

        public bool Empty => Quiet.Count == 0 && Pending.Count == 0;
    }

    /// <summary>Quy tắc bộ dữ liệu chung — thuần, test <c>ProjectShareTests</c>.</summary>
    public static class ProjectShareRules
    {
        public const string Info = "project.info";
        public const string Levels = "project.levels";
        public const string Grid = "project.grid";

        /// <summary>Bản ghi NOD thuộc bộ chung (danh sách cho phép — bản ghi riêng từng file như TPA_INDEX, TPA_XREF_NORMALIZE, nền đối tác, block nhóm KHÔNG vào bộ).</summary>
        public static readonly IReadOnlyList<string> RecordKeys = new[]
        {
            ProjectStorage.Key, SettingsStorage.DictionaryKey, WallTypeStorage.Key, DoorTypeStorage.Key, ColumnTypeStorage.Key, BeamTypeStorage.Key, SlabTypeStorage.Key,
            LintelStorage.Key, ScenarioStorage.TemplatesKey,
        };

        /// <summary>Các mục của bộ (bản ghi khung công trình tách ba mục: thông tin / tầng / lưới).</summary>
        public static readonly IReadOnlyList<string> Sections = new[]
        {
            Info, Levels, Grid, SettingsStorage.DictionaryKey, WallTypeStorage.Key, DoorTypeStorage.Key, ColumnTypeStorage.Key, BeamTypeStorage.Key, SlabTypeStorage.Key,
            LintelStorage.Key, ScenarioStorage.TemplatesKey,
        };

        /// <summary>Mục kiểu đối tượng: đổi kiểu ĐANG DÙNG trong file = đổi bản vẽ (câu 3), kiểu mới / chưa dùng = ngầm.</summary>
        private static readonly IReadOnlyList<string> TypeSections = new[] { WallTypeStorage.Key, DoorTypeStorage.Key, ColumnTypeStorage.Key, BeamTypeStorage.Key, SlabTypeStorage.Key };

        public static bool IsTypeSection(string section) => TypeSections.Contains(section);

        /// <summary>Tên ngắn của mục (thông báo).</summary>
        public static string Title(string section) => section switch
        {
            Info => "thông tin dự án",
            Levels => "tầng & cao độ",
            Grid => "lưới trục",
            SettingsStorage.DictionaryKey => "⚙ Tiêu chuẩn",
            WallTypeStorage.Key => "kiểu tường",
            DoorTypeStorage.Key => "kiểu cửa",
            ColumnTypeStorage.Key => "kiểu cột",
            BeamTypeStorage.Key => "kiểu dầm",
            SlabTypeStorage.Key => "kiểu sàn",
            LintelStorage.Key => "lanh tô",
            ScenarioStorage.TemplatesKey => "kịch bản bản vẽ",
            _ => section,
        };

        /// <summary>Dấu từng mục của một file (bản ghi hỏng / của bản tool mới hơn → bỏ mục đó, không lỗi).</summary>
        public static Dictionary<string, string> Hashes(IReadOnlyDictionary<string, DataEnvelope> records)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string section in Sections)
            {
                if (Part(records, section) is string json)
                {
                    result[section] = DeployFingerprint.Hash(json);
                }
            }

            return result;
        }

        /// <summary>Nội dung chuẩn (JSON) của một mục; không có / không đọc được → null.</summary>
        public static string? Part(IReadOnlyDictionary<string, DataEnvelope>? records, string section)
        {
            if (records is null)
            {
                return null;
            }

            try
            {
                if (section == Info || section == Levels || section == Grid)
                {
                    if (!(Project(records) is ProjectModel project))
                    {
                        return null;
                    }

                    // Mục chưa ai thiết lập (khung công trình mới: lưới mặc định 3 × 3, chưa có tầng, thông tin trống) = KHÔNG có — không bao giờ chép đè lên mục thật của file
                    // khác (người dùng 03/12: lưới mặc định của file tổng đã đè lưới đã chuẩn hóa của xref).
                    if (section == Info)
                    {
                        string info = JsonCodec.Serialize(new InfoPart(project));
                        return info == DefaultInfo.Value ? null : info;
                    }

                    if (section == Levels)
                    {
                        return project.Levels.Count == 0 ? null : JsonCodec.Serialize(new LevelsPart(project));
                    }

                    return Grids.XrefGrid.IsEmpty(project.Grid) ? null : JsonCodec.Serialize(project.Grid);
                }

                return records.TryGetValue(section, out DataEnvelope? envelope) && Valid(section, envelope) ? envelope.Type + "|" + envelope.Payload : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static readonly Lazy<string> DefaultInfo = new Lazy<string>(() => JsonCodec.Serialize(new InfoPart(new ProjectModel())));

        /// <summary>Khung công trình đã lưu; không có / hỏng → null.</summary>
        public static ProjectModel? Project(IReadOnlyDictionary<string, DataEnvelope>? records)
        {
            try
            {
                return records != null && records.TryGetValue(ProjectStorage.Key, out DataEnvelope? envelope) && envelope.Type == ProjectStorage.DataType
                    ? ProjectStorage.Serializer.Unwrap(envelope)
                    : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Bản ghi đọc được bằng tool này (loại đúng, phiên bản không mới hơn, giải mã được).</summary>
        public static bool Valid(string key, DataEnvelope? envelope)
        {
            if (envelope is null)
            {
                return false;
            }

            try
            {
                switch (key)
                {
                    case ProjectStorage.Key: return envelope.Type == ProjectStorage.DataType && ProjectStorage.Serializer.Unwrap(envelope) != null;
                    case SettingsStorage.DictionaryKey: return envelope.Type == SettingsStorage.DataType && SettingsStorage.Serializer.Unwrap(envelope) != null;
                    case WallTypeStorage.Key: return envelope.Type == WallTypeStorage.DataType && WallTypeStorage.Serializer.Unwrap(envelope) != null;
                    case DoorTypeStorage.Key: return envelope.Type == DoorTypeStorage.DataType && DoorTypeStorage.Serializer.Unwrap(envelope) != null;
                    case ColumnTypeStorage.Key: return envelope.Type == ColumnTypeStorage.DataType && ColumnTypeStorage.Serializer.Unwrap(envelope) != null;
                    case BeamTypeStorage.Key: return envelope.Type == BeamTypeStorage.DataType && BeamTypeStorage.Serializer.Unwrap(envelope) != null;
                    case SlabTypeStorage.Key: return envelope.Type == SlabTypeStorage.DataType && SlabTypeStorage.Serializer.Unwrap(envelope) != null;
                    case LintelStorage.Key: return envelope.Type == LintelStorage.DataType && LintelStorage.Serializer.Unwrap(envelope) != null;
                    case ScenarioStorage.TemplatesKey: return envelope.Type == ScenarioStorage.TemplatesType && ScenarioStorage.Templates.Unwrap(envelope) != null;
                    default: return false;
                }
            }
            catch (Exception)
            {
                return false; // hỏng / bản tool mới hơn → bỏ mục này (mục BẮT BUỘC của spec)
            }
        }

        /// <summary>Giờ sửa của mục ở một file: dấu còn khớp lúc tool ghi → giờ đã ghi; khác (người dùng sửa sau đó) → giờ thay đổi của file.</summary>
        public static long Modified(ShareFile file, string section, string hash)
        {
            ShareSection? stamped = file.Share?.Section(section);
            return stamped != null && stamped.Hash == hash && stamped.Modified > 0 ? stamped.Modified : Unstamped(file, stamped);
        }

        /// <summary>Giờ của thay đổi chưa đóng dấu: giờ lưu file, không sớm hơn lần tool ghi dấu mục đó (sửa xảy ra SAU lần ghi dấu).</summary>
        private static long Unstamped(ShareFile file, ShareSection? stamped) => Math.Max(file.ChangedUtc.ToUniversalTime().Ticks, (stamped?.Modified ?? 0) + 1);

        /// <summary>
        /// Giờ sửa từng mục của bản vẽ ĐANG MỞ, theo dõi trong phiên (người dùng 03/12: sửa ở file này, Ctrl+S, sang file kia thấy báo cập nhật — hai chiều): dấu như lần xem
        /// trước → giữ giờ lần trước; khớp dấu đã ghi trong file → giờ đã ghi; lần đầu xem (<paramref name="seen"/> null) → giờ lưu file; dấu mới so với lần xem trước → bây giờ
        /// (vừa sửa). Không dựa vào "bản vẽ đang có sửa chưa lưu" — mọi thao tác vẽ đều làm bản vẽ "có sửa", làm file đang xem luôn thắng.
        /// </summary>
        public static List<ShareSection> Clock(ShareFile file, IReadOnlyList<ShareSection>? seen, DateTime nowUtc)
        {
            var result = new List<ShareSection>();
            foreach (KeyValuePair<string, string> hash in Hashes((file ?? throw new ArgumentNullException(nameof(file))).Records))
            {
                ShareSection? before = seen?.FirstOrDefault(s => s.Key == hash.Key);
                ShareSection? stamped = file.Share?.Section(hash.Key);
                long time = before != null && before.Hash == hash.Value ? before.Modified
                    : stamped != null && stamped.Hash == hash.Value && stamped.Modified > 0 ? stamped.Modified
                    : seen is null ? Unstamped(file, stamped)
                    : Math.Max(nowUtc.ToUniversalTime().Ticks, (stamped?.Modified ?? 0) + 1);
                result.Add(new ShareSection { Key = hash.Key, Hash = hash.Value, Modified = time });
            }

            return result;
        }

        /// <summary>
        /// Tool vừa ghi bản ghi <paramref name="recordKey"/> của bộ (trong lệnh của người dùng): mục đổi dấu → giờ = bây giờ; mục thành trống → bỏ. Trả bộ mới, hoặc null nếu không đổi /
        /// bản ghi không thuộc bộ. Ghi cùng giao dịch với lệnh → một bước UNDO (không ghi lúc lưu — Ctrl+Z sau Ctrl+S không phải bấm thêm).
        /// </summary>
        public static ProjectShare? Touch(ProjectShare share, string recordKey, DataEnvelope envelope, DateTime nowUtc)
        {
            if (share is null || !RecordKeys.Contains(recordKey))
            {
                return null;
            }

            var records = new Dictionary<string, DataEnvelope>(StringComparer.Ordinal) { [recordKey] = envelope };
            IEnumerable<string> sections = recordKey == ProjectStorage.Key ? new[] { Info, Levels, Grid } : new[] { recordKey };
            ProjectShare next = share.Clone();
            bool changed = false;
            foreach (string section in sections)
            {
                string? part = Part(records, section);
                ShareSection? old = next.Section(section);
                if (part is null)
                {
                    changed |= old != null && next.Sections.Remove(old);
                    continue;
                }

                string hash = DeployFingerprint.Hash(part);
                if (old != null && old.Hash == hash)
                {
                    continue;
                }

                long time = Math.Max(nowUtc.ToUniversalTime().Ticks, (old?.Modified ?? 0) + 1);
                if (old is null)
                {
                    next.Sections.Add(new ShareSection { Key = section, Hash = hash, Modified = time });
                }
                else
                {
                    old.Hash = hash;
                    old.Modified = time;
                }

                changed = true;
            }

            return changed ? next : null;
        }

        /// <summary>Bản <paramref name="file"/> mang giờ sửa theo <see cref="Clock"/> (file chưa có bộ → giữ nguyên).</summary>
        public static ShareFile WithSections(ShareFile file, IEnumerable<ShareSection> sections)
        {
            if (file?.Share is null)
            {
                return file!;
            }

            ProjectShare share = file.Share.Clone();
            share.Sections = sections.Select(s => new ShareSection { Key = s.Key, Hash = s.Hash, Modified = s.Modified }).ToList();
            return new ShareFile(file.Name, file.Path, share, file.Records, file.ChangedUtc);
        }

        /// <summary>
        /// Mục lấy khi file nhận bộ của <paramref name="source"/> (gán bộ / chuẩn hóa xref): CHỈ mục file này chưa có + kiểu (gộp theo mã, không mất kiểu nào). Mục hai bên cùng có
        /// mà khác nhau → không chép đè; sau khi vào bộ, bên sửa sau cùng được báo ở file kia (icon Đồng bộ) — người dùng bấm mới ghi.
        /// </summary>
        public static List<ShareTake> JoinTakes(ShareFile self, ShareFile source)
        {
            var takes = new List<ShareTake>();
            Dictionary<string, string> mine = Hashes(self.Records);
            foreach (KeyValuePair<string, string> section in Hashes(source.Records))
            {
                bool missing = !mine.TryGetValue(section.Key, out string? hash);
                if (missing || (IsTypeSection(section.Key) && hash != section.Value))
                {
                    List<string> lines = Describe(section.Key, self.Records, source.Records, null).Lines;
                    if (!missing && lines.Count == 0)
                    {
                        continue; // kiểu bên kia đều đã có ở đây
                    }

                    takes.Add(new ShareTake(section.Key, source, section.Value, Modified(source, section.Key, section.Value), lines));
                }
            }

            return takes;
        }

        /// <summary>
        /// So bộ của <paramref name="self"/> với các file cùng mã bộ: mỗi mục, bên sửa sau cùng thắng (câu 6). Thắng là file khác → lấy: kiểu đang dùng / tầng / lưới / mã dự án đổi =
        /// chờ bấm (câu 2, 3 — tool không tự sửa bản vẽ); còn lại ngầm.
        /// </summary>
        /// <param name="usedTypes">Mã kiểu đang có đối tượng dùng trong <paramref name="self"/>.</param>
        public static SharePlan Plan(ShareFile self, IEnumerable<ShareFile> others, ICollection<string>? usedTypes)
        {
            if (self is null)
            {
                throw new ArgumentNullException(nameof(self));
            }

            var plan = new SharePlan();
            if (self.Share is null || self.Share.Id.Length == 0)
            {
                return plan;
            }

            List<ShareFile> same = (others ?? Enumerable.Empty<ShareFile>())
                .Where(o => o?.Share != null && o.Share.Id == self.Share.Id && !SamePath(o.Path, self.Path)).ToList();
            Dictionary<string, string> mine = Hashes(self.Records);
            var theirs = same.Select(o => (File: o, Hashes: Hashes(o.Records))).ToList();
            foreach (string section in Sections)
            {
                mine.TryGetValue(section, out string? myHash);
                long myTime = myHash is null ? long.MinValue : Modified(self, section, myHash);
                (ShareFile File, string Hash, long Time)? best = null;
                foreach ((ShareFile file, Dictionary<string, string> hashes) in theirs)
                {
                    if (!hashes.TryGetValue(section, out string? hash) || hash == myHash)
                    {
                        continue;
                    }

                    long time = Modified(file, section, hash);
                    if (time > myTime && (best is null || time > best.Value.Time))
                    {
                        best = (file, hash, time);
                    }
                }

                if (best is null)
                {
                    continue;
                }

                (bool drawing, List<string> lines) = Describe(section, self.Records, best.Value.File.Records, usedTypes);
                if (IsTypeSection(section) && lines.Count == 0)
                {
                    continue; // bên kia chỉ thiếu kiểu của file này — gộp theo mã nên không có gì để lấy
                }

                var take = new ShareTake(section, best.Value.File, best.Value.Hash, best.Value.Time, lines);
                (drawing ? plan.Pending : plan.Quiet).Add(take);
            }

            return plan;
        }

        /// <summary>
        /// Bản ghi mới của file sau khi lấy <paramref name="takes"/>: bản ghi thường thay nguyên; khung công trình ghép từng phần (thông tin / tầng / lưới) vào khung của file (chưa có →
        /// lấy cả khung bên kia). Trả (bản ghi thay, khung công trình mới hoặc null).
        /// </summary>
        public static (Dictionary<string, DataEnvelope> Records, ProjectModel? Project) Merge(IReadOnlyDictionary<string, DataEnvelope> mine, IEnumerable<ShareTake> takes)
        {
            var records = new Dictionary<string, DataEnvelope>(StringComparer.Ordinal);
            ProjectModel? project = null;
            foreach (ShareTake take in takes ?? Enumerable.Empty<ShareTake>())
            {
                if (take.Section == Info || take.Section == Levels || take.Section == Grid)
                {
                    if (!(Project(take.From.Records) is ProjectModel source))
                    {
                        continue;
                    }

                    project ??= Project(mine) ?? source.Clone();
                    if (take.Section == Info)
                    {
                        new InfoPart(source).ApplyTo(project);
                    }
                    else if (take.Section == Levels)
                    {
                        new LevelsPart(source).ApplyTo(project);
                    }
                    else
                    {
                        project.Grid = source.Grid?.Clone() ?? project.Grid;
                    }

                    continue;
                }

                if (take.From.Records.TryGetValue(take.Section, out DataEnvelope? envelope) && Valid(take.Section, envelope))
                {
                    records[take.Section] = IsTypeSection(take.Section) && mine.TryGetValue(take.Section, out DataEnvelope? own) && Valid(take.Section, own)
                        ? UnionTypes(take.Section, envelope!, own!)
                        : envelope!;
                }
            }

            return (records, project);
        }

        /// <summary>Kiểu của bên kia (mới hơn) + kiểu chỉ file này có (khác mã và khác tên) — không bao giờ mất kiểu đang dùng.</summary>
        private static DataEnvelope UnionTypes(string section, DataEnvelope theirs, DataEnvelope mine)
        {
            DataEnvelope Union<TSet, TItem>(EnvelopeSerializer<TSet> serializer, Func<TSet, List<TItem>> items, Func<TItem, string> id, Func<TItem, string> code)
            {
                TSet result = serializer.Unwrap(theirs);
                List<TItem> list = items(result);
                var ids = new HashSet<string>(list.Select(id), StringComparer.Ordinal);
                var codes = new HashSet<string>(list.Select(code).Where(c => !string.IsNullOrEmpty(c)), StringComparer.OrdinalIgnoreCase);
                foreach (TItem item in items(serializer.Unwrap(mine)))
                {
                    if (!string.IsNullOrEmpty(id(item)) && !ids.Contains(id(item)) && (string.IsNullOrEmpty(code(item)) || !codes.Contains(code(item))))
                    {
                        ids.Add(id(item));
                        list.Add(item);
                    }
                }

                return serializer.Wrap(result);
            }

            switch (section)
            {
                case WallTypeStorage.Key: return Union(WallTypeStorage.Serializer, s => s.Types, t => t.Id, t => t.Code);
                case DoorTypeStorage.Key: return Union(DoorTypeStorage.Serializer, s => s.Types, t => t.Id, t => t.Code);
                case ColumnTypeStorage.Key: return Union(ColumnTypeStorage.Serializer, s => s.Types, t => t.Id, t => t.Code);
                case BeamTypeStorage.Key: return Union(BeamTypeStorage.Serializer, s => s.Types, t => t.Id, t => t.Code);
                case SlabTypeStorage.Key: return Union(SlabTypeStorage.Serializer, s => s.Types, t => t.Id, t => t.Code);
                default: return theirs;
            }
        }

        /// <summary>
        /// Dấu mới của file sau khi ghi: mục vừa lấy mang giờ của bên kia; mục khác — dấu còn khớp thì giữ giờ cũ, khác (file này sửa) thì giờ thay đổi của file.
        /// </summary>
        public static ProjectShare Stamp(ProjectShare share, IReadOnlyDictionary<string, DataEnvelope> recordsAfter, IEnumerable<ShareTake>? takes, DateTime changedUtc)
        {
            ProjectShare next = (share ?? throw new ArgumentNullException(nameof(share))).Clone();
            var taken = (takes ?? Enumerable.Empty<ShareTake>()).ToDictionary(t => t.Section, StringComparer.Ordinal);
            var sections = new List<ShareSection>();
            foreach (KeyValuePair<string, string> hash in Hashes(recordsAfter))
            {
                ShareSection? old = share.Section(hash.Key);
                long time = taken.TryGetValue(hash.Key, out ShareTake? take) && take.Hash == hash.Value ? take.Modified
                    : old != null && old.Hash == hash.Value && old.Modified > 0 ? old.Modified
                    : changedUtc.ToUniversalTime().Ticks;
                sections.Add(new ShareSection { Key = hash.Key, Hash = hash.Value, Modified = time });
            }

            next.Sections = sections;
            return next;
        }

        /// <summary>Lập bộ mới từ file (câu 4 — "Lập bộ mới từ file này"): mã mới, file này là file chính.</summary>
        public static ProjectShare Create(string mainName, IReadOnlyDictionary<string, DataEnvelope> records, DateTime nowUtc) =>
            Stamp(new ProjectShare { Id = Guid.NewGuid().ToString("D"), MainName = mainName ?? string.Empty }, records, null, nowUtc);

        /// <summary>
        /// File nhận bộ của <paramref name="source"/> (câu 4): cùng mã + file chính; dấu = dấu của bên kia (vừa chép y hệt); nhớ file nguồn (đường dẫn tương đối) để lần sau đọc so.
        /// </summary>
        public static ProjectShare Join(ShareFile source, string mainPathFromHere, string sourcePathFromHere)
        {
            ProjectShare share = (source?.Share ?? throw new ArgumentException("File nguồn chưa có bộ dữ liệu.", nameof(source))).Clone();
            share.MainPath = mainPathFromHere ?? string.Empty;
            share.Sources = string.IsNullOrEmpty(sourcePathFromHere) ? new List<string>() : new List<string> { sourcePathFromHere };
            share.Sections = Hashes(source.Records).Select(h => new ShareSection { Key = h.Key, Hash = h.Value, Modified = Modified(source, h.Key, h.Value) }).ToList();
            return share;
        }

        /// <summary>Khóa gộp ứng viên (câu 4 — "bộ thông tin giống nhau chỉ hiện 1 dòng"): mã bộ + dấu mọi mục.</summary>
        public static string GroupKey(ShareFile file) =>
            (file?.Share?.Id ?? string.Empty) + "|" + string.Join(";", Hashes(file?.Records ?? new Dictionary<string, DataEnvelope>()).OrderBy(h => h.Key, StringComparer.Ordinal).Select(h => h.Key + "=" + h.Value));

        /// <summary>Mục có thay đổi bản vẽ không + dòng mô tả.</summary>
        public static (bool Drawing, List<string> Lines) Describe(string section, IReadOnlyDictionary<string, DataEnvelope> mine, IReadOnlyDictionary<string, DataEnvelope> theirs,
            ICollection<string>? usedTypes)
        {
            var lines = new List<string>();
            try
            {
                if (section == Info)
                {
                    ProjectInfo? a = Project(mine)?.Info;
                    ProjectInfo? b = Project(theirs)?.Info;
                    string codeA = ToolBlockNames.CodeOf(a), codeB = ToolBlockNames.CodeOf(b);
                    if (!string.Equals(codeA, codeB, StringComparison.Ordinal))
                    {
                        lines.Add($"Mã dự án: {codeA} → {codeB}");
                        return (true, lines); // mã dự án = tên block của tool đổi theo
                    }

                    lines.Add("Thông tin dự án");
                    return (false, lines);
                }

                if (section == Levels)
                {
                    lines.AddRange(LevelLines(Project(mine), Project(theirs)));
                    return (true, lines.Count > 0 ? lines : new List<string> { "Tầng & cao độ" });
                }

                if (section == Grid)
                {
                    lines.Add(GridLine(Project(mine)?.Grid, Project(theirs)?.Grid));
                    return (true, lines);
                }

                if (IsTypeSection(section))
                {
                    Dictionary<string, (string Code, string Json)> a = TypeItems(section, mine);
                    Dictionary<string, (string Code, string Json)> b = TypeItems(section, theirs);
                    bool drawing = false;
                    string title = Title(section);
                    string name = char.ToUpperInvariant(title[0]) + title.Substring(1);
                    foreach (string id in a.Keys.Union(b.Keys).OrderBy(i => i, StringComparer.Ordinal))
                    {
                        bool inA = a.TryGetValue(id, out var left), inB = b.TryGetValue(id, out var right);
                        if (inA && inB && left.Json == right.Json)
                        {
                            continue;
                        }

                        if (!inB)
                        {
                            continue; // kiểu chỉ file này có: giữ (gộp theo mã)
                        }

                        bool used = usedTypes != null && usedTypes.Contains(id);
                        drawing |= used;
                        lines.Add(!inA ? $"{name} {right.Code}: thêm" : $"{name} {right.Code}: đổi" + (used ? " (đang dùng)" : string.Empty));
                    }

                    return (drawing, lines);
                }
            }
            catch (Exception)
            {
                // Mô tả chỉ để đọc — lỗi đọc dữ liệu không làm hỏng so bộ.
            }

            lines.Add(Title(section));
            return (false, lines);
        }

        private static IEnumerable<string> LevelLines(ProjectModel? mine, ProjectModel? theirs)
        {
            List<BuildingLevel> a = mine?.Levels ?? new List<BuildingLevel>();
            List<BuildingLevel> b = theirs?.Levels ?? new List<BuildingLevel>();
            foreach (BuildingLevel level in b)
            {
                BuildingLevel? old = a.FirstOrDefault(l => l.Id == level.Id) ?? a.FirstOrDefault(l => string.Equals(l.Name, level.Name, StringComparison.OrdinalIgnoreCase));
                if (old is null)
                {
                    yield return $"Thêm {level.Name} (cos {Number(level.Elevation)})";
                }
                else if (Math.Abs(old.Elevation - level.Elevation) > 0.5)
                {
                    yield return $"{level.Name}: cos {Number(old.Elevation)} → {Number(level.Elevation)}";
                }
                else if (!string.Equals(old.Name, level.Name, StringComparison.Ordinal))
                {
                    yield return $"Đổi tên {old.Name} → {level.Name}";
                }
                else if (Math.Abs(old.BeamDepth - level.BeamDepth) > 0.5)
                {
                    yield return $"{level.Name}: cao dầm {Number(old.BeamDepth)} → {Number(level.BeamDepth)}";
                }
            }

            foreach (BuildingLevel level in a.Where(l => !b.Any(n => n.Id == l.Id || string.Equals(n.Name, l.Name, StringComparison.OrdinalIgnoreCase))))
            {
                yield return $"Bỏ {level.Name}";
            }

            if (mine != null && theirs != null && Math.Abs(mine.DefaultBeamDepth - theirs.DefaultBeamDepth) > 0.5)
            {
                yield return $"Cao dầm mặc định: {Number(mine.DefaultBeamDepth)} → {Number(theirs.DefaultBeamDepth)}";
            }
        }

        private static string GridLine(Grids.GridSystem? mine, Grids.GridSystem? theirs)
        {
            List<string> a = mine?.Axes?.Select(x => x.Name).ToList() ?? new List<string>();
            List<string> b = theirs?.Axes?.Select(x => x.Name).ToList() ?? new List<string>();
            List<string> added = b.Except(a).ToList();
            List<string> removed = a.Except(b).ToList();
            var parts = new List<string>();
            if (added.Count > 0)
            {
                parts.Add("thêm trục " + string.Join(", ", added.Take(6)));
            }

            if (removed.Count > 0)
            {
                parts.Add("bỏ trục " + string.Join(", ", removed.Take(6)));
            }

            return "Lưới: " + (parts.Count > 0 ? string.Join("; ", parts) : "đổi nhịp / vị trí trục");
        }

        private static string Number(double value) => Math.Round(value).ToString("0", CultureInfo.InvariantCulture);

        /// <summary>Kiểu theo mã → (mã hiển thị, JSON) của một bản ghi kiểu.</summary>
        public static Dictionary<string, (string Code, string Json)> TypeItems(string section, IReadOnlyDictionary<string, DataEnvelope> records)
        {
            var result = new Dictionary<string, (string Code, string Json)>(StringComparer.Ordinal);
            if (records is null || !records.TryGetValue(section, out DataEnvelope? envelope) || !Valid(section, envelope))
            {
                return result;
            }

            void Add<T>(string id, string code, T item)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    result[id] = (code ?? string.Empty, JsonCodec.Serialize(item));
                }
            }

            switch (section)
            {
                case WallTypeStorage.Key:
                    WallTypeStorage.Serializer.Unwrap(envelope).Types.ForEach(t => Add(t.Id, t.Code, t));
                    break;
                case DoorTypeStorage.Key:
                    DoorTypeStorage.Serializer.Unwrap(envelope).Types.ForEach(t => Add(t.Id, t.Code, t));
                    break;
                case ColumnTypeStorage.Key:
                    ColumnTypeStorage.Serializer.Unwrap(envelope).Types.ForEach(t => Add(t.Id, t.Code, t));
                    break;
                case BeamTypeStorage.Key:
                    BeamTypeStorage.Serializer.Unwrap(envelope).Types.ForEach(t => Add(t.Id, t.Code, t));
                    break;
                case SlabTypeStorage.Key:
                    SlabTypeStorage.Serializer.Unwrap(envelope).Types.ForEach(t => Add(t.Id, t.Code, t));
                    break;
            }

            return result;
        }

        /// <summary>Đường dẫn tương đối từ thư mục của <paramref name="fromFile"/> tới <paramref name="target"/> (khác ổ đĩa → đầy đủ; thiếu → rỗng). Đường dẫn kiểu Windows, tính bằng chữ (không phụ thuộc máy chạy).</summary>
        public static string Relative(string? fromFile, string? target)
        {
            if (string.IsNullOrWhiteSpace(target))
            {
                return string.Empty;
            }

            if (string.IsNullOrWhiteSpace(fromFile) || !(Split(target!) is (string targetRoot, List<string> to)) || !(Split(fromFile!) is (string baseRoot, List<string> from))
                || !string.Equals(baseRoot, targetRoot, StringComparison.OrdinalIgnoreCase))
            {
                return Normalize(target!);
            }

            from.RemoveAt(from.Count - 1); // thư mục của file
            int common = 0;
            while (common < from.Count && common < to.Count && string.Equals(from[common], to[common], StringComparison.OrdinalIgnoreCase))
            {
                common++;
            }

            return string.Join(Slash, Enumerable.Repeat("..", from.Count - common).Concat(to.Skip(common)));
        }

        /// <summary>Đường dẫn đầy đủ của <paramref name="relative"/> tính từ thư mục file <paramref name="fromFile"/>; không tính được → rỗng.</summary>
        public static string Resolve(string? fromFile, string? relative)
        {
            if (string.IsNullOrWhiteSpace(relative))
            {
                return string.Empty;
            }

            if (Split(relative!) != null)
            {
                return Normalize(relative!);
            }

            if (string.IsNullOrWhiteSpace(fromFile) || !(Split(fromFile!) is (string root, List<string> parts)))
            {
                return string.Empty;
            }

            parts.RemoveAt(parts.Count - 1);
            Walk(parts, relative!.Replace('/', SlashChar).Split(SlashChar));
            return Join(root, parts);
        }

        public static bool SamePath(string? a, string? b) =>
            !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Normalize(a!), Normalize(b!), StringComparison.OrdinalIgnoreCase);

        private const char SlashChar = (char)92; // dấu gạch ngược của Windows

        private static readonly string Slash = SlashChar.ToString();

        /// <summary>Đường dẫn tuyệt đối kiểu Windows đã gọn (bỏ ".", ".."); không tuyệt đối → giữ nguyên chữ.</summary>
        private static string Normalize(string path) => Split(path) is (string root, List<string> parts) ? Join(root, parts) : path.Replace('/', SlashChar);

        private static string Join(string root, List<string> parts) => root + string.Join(Slash, parts);

        private static void Walk(List<string> parts, IEnumerable<string> more)
        {
            foreach (string part in more)
            {
                if (part.Length == 0 || part == ".")
                {
                    continue;
                }

                if (part == "..")
                {
                    if (parts.Count > 0)
                    {
                        parts.RemoveAt(parts.Count - 1);
                    }
                }
                else
                {
                    parts.Add(part);
                }
            }
        }

        /// <summary>Tách gốc (ổ đĩa "D:" hoặc ổ mạng "máy / chia sẻ") + các phần (đã bỏ ".", ".."); không phải đường dẫn tuyệt đối → null.</summary>
        private static (string Root, List<string> Parts)? Split(string path)
        {
            string p = path.Trim().Replace('/', SlashChar);
            string root;
            string rest;
            if (p.Length >= 2 && char.IsLetter(p[0]) && p[1] == ':')
            {
                root = char.ToUpperInvariant(p[0]) + ":" + Slash;
                rest = p.Substring(2);
            }
            else if (p.StartsWith(Slash + Slash, StringComparison.Ordinal))
            {
                string[] unc = p.Substring(2).Split(new[] { SlashChar }, 3);
                if (unc.Length < 2)
                {
                    return null;
                }

                root = Slash + Slash + unc[0] + Slash + unc[1] + Slash;
                rest = unc.Length > 2 ? unc[2] : string.Empty;
            }
            else
            {
                return null;
            }

            var parts = new List<string>();
            Walk(parts, rest.Split(SlashChar));
            return (root, parts);
        }

        /// <summary>Phần "thông tin" của khung công trình (không gồm tầng, lưới, tầng đang vẽ).</summary>
        [DataContract]
        private sealed class InfoPart
        {
            public InfoPart(ProjectModel project)
            {
                Info = project.Info;
                MarkerBlock = project.LevelMarkerBlock ?? string.Empty;
                MarkerScale = project.LevelMarkerScale;
                SectionCut = project.SectionCutBlock;
            }

            [DataMember(Name = "info", Order = 1)]
            public ProjectInfo Info { get; set; }

            [DataMember(Name = "markerBlock", Order = 2)]
            public string MarkerBlock { get; set; }

            [DataMember(Name = "markerScale", Order = 3)]
            public double MarkerScale { get; set; }

            [DataMember(Name = "sectionCut", Order = 4)]
            public SectionCutBlockMap SectionCut { get; set; }

            public void ApplyTo(ProjectModel project)
            {
                ProjectModel copy = JsonCodec.Deserialize<ProjectModel>(JsonCodec.Serialize(new ProjectModel { Info = Info, LevelMarkerBlock = MarkerBlock, LevelMarkerScale = MarkerScale, SectionCutBlock = SectionCut }));
                project.Info = copy.Info;
                project.LevelMarkerBlock = copy.LevelMarkerBlock;
                project.LevelMarkerScale = copy.LevelMarkerScale;
                project.SectionCutBlock = copy.SectionCutBlock;
            }
        }

        /// <summary>Phần "tầng" của khung công trình.</summary>
        [DataContract]
        private sealed class LevelsPart
        {
            public LevelsPart(ProjectModel project)
            {
                Levels = project.Levels;
                BeamDepth = project.DefaultBeamDepth;
            }

            [DataMember(Name = "levels", Order = 1)]
            public List<BuildingLevel> Levels { get; set; }

            [DataMember(Name = "beamDepth", Order = 2)]
            public double BeamDepth { get; set; }

            public void ApplyTo(ProjectModel project)
            {
                project.Levels = Levels.Select(l => l.Clone()).ToList();
                project.DefaultBeamDepth = BeamDepth;
                if (!project.Levels.Any(l => l.Id == project.CurrentLevelId))
                {
                    project.CurrentLevelId = project.Levels.FirstOrDefault()?.Id ?? string.Empty;
                }
            }
        }
    }
}
