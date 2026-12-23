using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Một món chọn được trên mini panel Đặt đồ: nguồn + khóa + mã, tên, loại, phòng + số đo. Đồ dựng sẵn đổi được rộng × sâu; block giữ cỡ thật.
    /// </summary>
    public sealed class FurnitureChoice
    {
        public FurnitureChoice(string source, string key, string name, string category, double width, double depth)
        {
            Source = source ?? string.Empty;
            Key = key ?? string.Empty;
            Name = name ?? string.Empty;
            Category = category ?? string.Empty;
            Width = width;
            Depth = depth;
            Rooms = new[] { Category };
        }

        public string Source { get; }

        public string Key { get; }

        public string Name { get; }

        /// <summary>Nhóm trên bảng thống kê.</summary>
        public string Category { get; }

        /// <summary>Mã đồ (rỗng = chưa có mã).</summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>Loại đồ = chủ đề (Bồn cầu, Lavabo…).</summary>
        public string Topic { get; set; } = string.Empty;

        public IReadOnlyList<string> Rooms { get; set; }

        public double Width { get; set; }

        public double Depth { get; set; }

        public double Height { get; set; }

        public double Elevation { get; set; }

        public double Clear { get; set; }

        public double Middle { get; set; }

        /// <summary>Số đo đã được người dùng "Lưu vào mẫu" (khác bản gốc).</summary>
        public bool IsCustom { get; set; }

        /// <summary>Mẫu ba mặt của file thư viện; file thường / block bản vẽ: chỉ có hình để xem (<see cref="FurnitureModel.Loose"/>) hoặc null.</summary>
        public FurnitureModel? Model { get; set; }

        public bool IsBuiltin => Source == FurnitureSource.Builtin;

        /// <summary>Mẫu đủ ba mặt của tool — đặt ra bản vẽ theo mẫu này (không phải chép nguyên file).</summary>
        public bool HasModel => Model != null && !Model.Loose;

        /// <summary>Đổi được rộng × sâu: đồ dựng sẵn, mẫu "Giãn". Block, mẫu "Cố định" giữ cỡ.</summary>
        public bool CanResize => IsBuiltin || (HasModel && !Model!.Fixed);

        public string Id => Source + ":" + Key;

        /// <summary>Chữ dưới ô hình: mã, không có mã → tên.</summary>
        public string Label => Code.Length > 0 ? Code : Name;

        public string SizeText => Width > 0 && Depth > 0 ? FurnitureRules.Mm(Width) + "×" + FurnitureRules.Mm(Depth) : "block";

        public static FurnitureChoice Of(FurnitureDefinition d)
        {
            if (d is null)
            {
                throw new ArgumentNullException(nameof(d));
            }

            return new FurnitureChoice(FurnitureSource.Builtin, d.Kind, d.Name, d.Category, d.Width, d.Depth)
            {
                Code = d.Code,
                Topic = d.Topic,
                Rooms = d.Rooms,
                Height = d.Height,
                Elevation = d.Elevation,
                Clear = d.Clear,
                Middle = d.Middle,
            };
        }

        /// <summary>Bản riêng để sửa số đo lúc đặt — không đụng mẫu trong thư viện.</summary>
        public FurnitureChoice Clone() => (FurnitureChoice)MemberwiseClone();

        /// <summary>Dữ liệu món đồ mới theo lựa chọn này.</summary>
        public Furniture ToItem() => new Furniture
        {
            Id = Guid.NewGuid().ToString("D"),
            Source = Source,
            Key = Key,
            Name = Name,
            Category = Category,
            Width = Width,
            Depth = Depth,
            Code = Code,
            Height = Height,
            Elevation = Elevation,
            Clear = Clear,
            Middle = Middle,
        };

        public override string ToString() => Label;
    }

    /// <summary>Số đo người dùng lưu riêng cho một mẫu (thu-vien.json).</summary>
    [DataContract]
    public sealed class FurnitureTemplate
    {
        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = string.Empty;

        [DataMember(Name = "width", Order = 2)]
        public double Width { get; set; }

        [DataMember(Name = "depth", Order = 3)]
        public double Depth { get; set; }

        [DataMember(Name = "height", Order = 4)]
        public double Height { get; set; }

        [DataMember(Name = "elevation", Order = 5)]
        public double Elevation { get; set; }

        [DataMember(Name = "clear", Order = 6)]
        public double Clear { get; set; }

        [DataMember(Name = "middle", Order = 7)]
        public double Middle { get; set; }
    }

    /// <summary>Chỗ của một món người dùng đã xếp lại: loại khác, hiện thêm ở phòng khác. File .dwg không dời chỗ nên đồ đã đặt vẫn nhận ra mẫu.</summary>
    [DataContract]
    public sealed class FurniturePlace
    {
        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = string.Empty;

        /// <summary>Loại mới; rỗng = như gốc.</summary>
        [DataMember(Name = "topic", Order = 2, EmitDefaultValue = false)]
        public string? Topic { get; set; }

        /// <summary>Các phòng hiện thêm.</summary>
        [DataMember(Name = "rooms", Order = 3, EmitDefaultValue = false)]
        public List<string>? Rooms { get; set; }
    }

    /// <summary>Phần người dùng của thư viện đồ: ★ hay dùng, số đo đã lưu vào mẫu, thứ tự + chỗ đã xếp. File <c>Thư viện\Nội thất\thu-vien.json</c>.</summary>
    [DataContract]
    public sealed class FurnitureLibraryState
    {
        [DataMember(Name = "version", Order = 1)]
        public int Version { get; set; } = 1;

        [DataMember(Name = "favorites", Order = 2)]
        public List<string> Favorites { get; set; } = new List<string>();

        [DataMember(Name = "templates", Order = 3)]
        public List<FurnitureTemplate> Templates { get; set; } = new List<FurnitureTemplate>();

        /// <summary>Thứ tự món người dùng đã kéo xếp; món không có trong danh sách đứng cuối loại của nó.</summary>
        [DataMember(Name = "order", Order = 4)]
        public List<string> Order { get; set; } = new List<string>();

        [DataMember(Name = "places", Order = 5)]
        public List<FurniturePlace> Places { get; set; } = new List<FurniturePlace>();

        /// <summary>Lấy lại nguyên trạng thái cũ (nút Hoàn tác).</summary>
        public void Restore(FurnitureLibraryState before)
        {
            FurnitureLibraryState copy = (before ?? throw new ArgumentNullException(nameof(before))).Copy();
            (Favorites, Templates, Order, Places) = (copy.Favorites, copy.Templates, copy.Order, copy.Places);
        }

        public FurnitureLibraryState Copy() => JsonCodec.Deserialize<FurnitureLibraryState>(JsonCodec.Serialize(this));

        /// <summary>Loại + phòng người dùng đã đổi, rồi xếp theo thứ tự đã kéo. Block trong bản vẽ không xếp, luôn ở cuối.</summary>
        public List<FurnitureChoice> Arrange(IEnumerable<FurnitureChoice> choices)
        {
            List<FurnitureChoice> list = (choices ?? Enumerable.Empty<FurnitureChoice>()).ToList();
            foreach (FurnitureChoice choice in list)
            {
                if (Places.LastOrDefault(p => string.Equals(p.Id, choice.Id, StringComparison.OrdinalIgnoreCase)) is FurniturePlace place)
                {
                    choice.Topic = string.IsNullOrWhiteSpace(place.Topic) ? choice.Topic : place.Topic!;
                    choice.Rooms = choice.Rooms.Concat(place.Rooms ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                }
            }

            if (Order.Count == 0)
            {
                return list;
            }

            var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Order.Count; i++)
            {
                rank[Order[i]] = i;
            }

            List<FurnitureChoice> result = list.Where(c => c.Source != FurnitureSource.Drawing && rank.ContainsKey(c.Id)).OrderBy(c => rank[c.Id]).ToList();
            foreach (FurnitureChoice added in list.Where(c => c.Source != FurnitureSource.Drawing && !rank.ContainsKey(c.Id)))
            {
                int last = result.FindLastIndex(c => string.Equals(c.Topic, added.Topic, StringComparison.OrdinalIgnoreCase) && c.Rooms.Intersect(added.Rooms, StringComparer.OrdinalIgnoreCase).Any());
                result.Insert(last < 0 ? result.Count : last + 1, added);
            }

            result.AddRange(list.Where(c => c.Source == FurnitureSource.Drawing));
            return result;
        }

        /// <summary>Kéo món <paramref name="id"/> tới trước / sau món <paramref name="target"/>. <paramref name="current"/> = danh sách đang hiện (đã xếp).</summary>
        public void Move(IEnumerable<FurnitureChoice> current, string id, string target, bool after)
        {
            List<string> ids = (current ?? Enumerable.Empty<FurnitureChoice>()).Where(c => c.Source != FurnitureSource.Drawing).Select(c => c.Id).ToList();
            if (id == target || !ids.Contains(target) || !ids.Remove(id))
            {
                return;
            }

            ids.Insert(ids.IndexOf(target) + (after ? 1 : 0), id);
            ids.AddRange(Order.Where(o => !ids.Contains(o, StringComparer.OrdinalIgnoreCase))); // món của máy khác, chưa thấy ở đây: giữ chỗ cuối
            Order = ids;
        }

        public void SetTopic(string id, string topic) => Place(id).Topic = topic;

        /// <summary>Hiện thêm món ở một phòng (phòng cũ giữ).</summary>
        public void AddRoom(string id, string room)
        {
            FurniturePlace place = Place(id);
            place.Rooms = (place.Rooms ?? new List<string>()).Concat(new[] { room }).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private FurniturePlace Place(string id)
        {
            FurniturePlace? place = Places.LastOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
            if (place is null)
            {
                Places.Add(place = new FurniturePlace { Id = id });
            }

            return place;
        }

        public bool IsFavorite(string id) => Favorites.Contains(id, StringComparer.OrdinalIgnoreCase);

        /// <summary>Bật / tắt ★; trả trạng thái mới.</summary>
        public bool ToggleFavorite(string id)
        {
            if (Favorites.RemoveAll(f => string.Equals(f, id, StringComparison.OrdinalIgnoreCase)) > 0)
            {
                return false;
            }

            Favorites.Add(id);
            return true;
        }

        /// <summary>Ghi số đo của <paramref name="choice"/> làm mẫu.</summary>
        public void SaveTemplate(FurnitureChoice choice)
        {
            if (choice is null)
            {
                throw new ArgumentNullException(nameof(choice));
            }

            ResetTemplate(choice.Id);
            Templates.Add(new FurnitureTemplate
            {
                Id = choice.Id,
                Width = choice.Width,
                Depth = choice.Depth,
                Height = choice.Height,
                Elevation = choice.Elevation,
                Clear = choice.Clear,
                Middle = choice.Middle,
            });
        }

        /// <summary>Bỏ số đo riêng → về bản gốc. Trả true nếu có gì để bỏ.</summary>
        public bool ResetTemplate(string id) => Templates.RemoveAll(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;

        /// <summary>Áp số đo đã lưu lên các lựa chọn (block: chỉ cao, cách sàn, vùng trống, tim).</summary>
        public void Apply(IEnumerable<FurnitureChoice> choices)
        {
            foreach (FurnitureChoice choice in choices ?? Enumerable.Empty<FurnitureChoice>())
            {
                FurnitureTemplate? saved = Templates.LastOrDefault(t => string.Equals(t.Id, choice.Id, StringComparison.OrdinalIgnoreCase));
                if (saved is null)
                {
                    continue;
                }

                if (choice.CanResize && saved.Width > 0 && saved.Depth > 0)
                {
                    choice.Width = saved.Width;
                    choice.Depth = saved.Depth;
                }

                choice.Height = saved.Height;
                choice.Elevation = saved.Elevation;
                choice.Clear = saved.Clear;
                choice.Middle = saved.Middle;
                choice.IsCustom = true;
            }
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Favorites = (Favorites ?? new List<string>()).Where(f => !string.IsNullOrWhiteSpace(f)).ToList();
            Templates = (Templates ?? new List<FurnitureTemplate>()).Where(t => t != null && !string.IsNullOrWhiteSpace(t.Id)).ToList();
            Order = (Order ?? new List<string>()).Where(o => !string.IsNullOrWhiteSpace(o)).ToList();
            Places = (Places ?? new List<FurniturePlace>()).Where(p => p != null && !string.IsNullOrWhiteSpace(p.Id)).ToList();
        }
    }

    /// <summary>Đọc / ghi <c>thu-vien.json</c>: ghi file tạm rồi thay; file hỏng → coi như trống và giữ lại bản hỏng khi ghi mới (không mất dữ liệu người dùng).</summary>
    public static class FurnitureLibraryStore
    {
        public const string FileName = "thu-vien.json";

        public static FurnitureLibraryState Read(string folder)
        {
            try
            {
                string path = Path.Combine(folder ?? string.Empty, FileName);
                return File.Exists(path) ? JsonCodec.Deserialize<FurnitureLibraryState>(File.ReadAllText(path, Encoding.UTF8)) ?? new FurnitureLibraryState() : new FurnitureLibraryState();
            }
            catch (Exception)
            {
                return new FurnitureLibraryState();
            }
        }

        /// <summary>Đọc bản mới nhất trên đĩa → <paramref name="change"/> → ghi (máy khác vừa sửa qua Google Drive không bị mất). Trả bản đã ghi.</summary>
        public static FurnitureLibraryState Update(string folder, Action<FurnitureLibraryState> change)
        {
            if (change is null)
            {
                throw new ArgumentNullException(nameof(change));
            }

            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, FileName);
            FurnitureLibraryState state = new FurnitureLibraryState();
            if (File.Exists(path))
            {
                try
                {
                    state = JsonCodec.Deserialize<FurnitureLibraryState>(File.ReadAllText(path, Encoding.UTF8)) ?? state;
                }
                catch (Exception ex) when (!(ex is IOException) && !(ex is UnauthorizedAccessException))
                {
                    File.Copy(path, path + ".hong", true);
                }
            }

            change(state);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonCodec.Serialize(state), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temp, path);
            return state;
        }
    }

    /// <summary>Lọc, xếp, tìm trong thư viện đồ theo phòng + chủ đề (spec furniture-free-place "Hàng chủ đề"). Thuần — test <c>FurnitureLibraryTests</c>.</summary>
    public static class FurnitureLibraryRules
    {
        public const int QuickCount = 5;

        /// <summary>Các phòng để chọn: phòng có sẵn, phòng (thư mục) người dùng thêm, rồi "Chưa xếp" / "Trong bản vẽ" khi có món.</summary>
        public static List<string> Rooms(IEnumerable<FurnitureChoice> choices)
        {
            List<string> used = (choices ?? Enumerable.Empty<FurnitureChoice>()).SelectMany(c => c.Rooms).Where(r => r.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var last = new[] { FurnitureRooms.Unsorted, FurnitureRooms.Drawing };
            return FurnitureRooms.BuiltIn
                .Concat(used.Where(r => !Has(FurnitureRooms.BuiltIn, r) && !Has(last, r)).OrderBy(r => r, StringComparer.CurrentCultureIgnoreCase))
                .Concat(last.Where(r => Has(used, r))).ToList();
        }

        /// <summary>Chủ đề (loại đồ) có trong một phòng, theo thứ tự thư viện.</summary>
        public static List<string> Topics(IEnumerable<FurnitureChoice> choices, string room) =>
            In(choices, room, string.Empty).Select(c => c.Topic).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>Món của phòng + chủ đề (chủ đề rỗng = tất cả), giữ thứ tự thư viện.</summary>
        public static List<FurnitureChoice> In(IEnumerable<FurnitureChoice> choices, string room, string topic) =>
            (choices ?? Enumerable.Empty<FurnitureChoice>())
                .Where(c => Has(c.Rooms, room) && (string.IsNullOrEmpty(topic) || string.Equals(c.Topic, topic, StringComparison.OrdinalIgnoreCase))).ToList();

        /// <summary>
        /// 5 ô mẫu: ★ hay dùng → dùng gần đây → thứ tự thư viện. <paramref name="currentId"/> (món đang trên con trỏ / đang chọn) luôn có mặt: chưa nằm trong 5 ô thì thế ô cuối.
        /// </summary>
        public static List<FurnitureChoice> Quick(IReadOnlyList<FurnitureChoice> choices, string room, string topic, FurnitureLibraryState? state, IReadOnlyList<string>? recent,
            string? currentId)
        {
            List<string> used = (recent ?? Array.Empty<string>()).ToList();
            int Recent(FurnitureChoice c)
            {
                int at = used.FindIndex(r => string.Equals(r, c.Id, StringComparison.OrdinalIgnoreCase));
                return at < 0 ? int.MaxValue : at;
            }

            List<FurnitureChoice> result = In(choices, room, topic)
                .OrderBy(c => state?.IsFavorite(c.Id) == true ? 0 : 1).ThenBy(Recent).Take(QuickCount).ToList(); // OrderBy giữ thứ tự gốc khi bằng nhau
            if (!string.IsNullOrEmpty(currentId) && result.All(c => c.Id != currentId) && choices.FirstOrDefault(c => c.Id == currentId) is FurnitureChoice current)
            {
                if (result.Count >= QuickCount)
                {
                    result.RemoveAt(result.Count - 1);
                }

                result.Add(current);
            }

            return result;
        }

        /// <summary>Tìm không dấu theo mã, tên, loại, phòng — ở MỌI phòng; mọi từ phải khớp. Rỗng → danh sách trống.</summary>
        public static List<FurnitureChoice> Search(IEnumerable<FurnitureChoice> choices, string? query)
        {
            string[] words = MoldingLibraryRules.Fold(query).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return new List<FurnitureChoice>();
            }

            return (choices ?? Enumerable.Empty<FurnitureChoice>()).Where(c =>
            {
                string text = MoldingLibraryRules.Fold(c.Code + " " + c.Name + " " + c.Topic + " " + string.Join(" ", c.Rooms));
                return words.All(text.Contains);
            }).ToList();
        }

        /// <summary>Tên phòng trên tag (WC1, Phòng ngủ master, P. khách…) → phòng của thư viện; không đoán được → null.</summary>
        public static string? RoomOf(string? roomName, IEnumerable<string>? rooms = null)
        {
            string name = " " + MoldingLibraryRules.Fold(roomName).Replace('.', ' ').Replace('-', ' ').Trim() + " ";
            if (name.Trim().Length == 0)
            {
                return null;
            }

            string? own = (rooms ?? Enumerable.Empty<string>()).FirstOrDefault(r => string.Equals(MoldingLibraryRules.Fold(r), name.Trim(), StringComparison.Ordinal));
            if (own != null)
            {
                return own;
            }

            bool Any(params string[] words) => words.Any(name.Contains);
            return Any(" wc", " w c ", "toilet", "ve sinh", " tam ", "phong tam", "giat") ? FurnitureRooms.Bath
                : Any(" ngu ", "master", "bedroom") ? FurnitureRooms.Bedroom
                : Any(" bep", " an ", "kitchen", "dining") ? FurnitureRooms.Kitchen
                : Any("khach", "sinh hoat", "living") ? FurnitureRooms.Living
                : Any("lam viec", "van phong", "doc sach", " hoc ", "office") ? FurnitureRooms.Work
                : null;
        }

        /// <summary>
        /// File thư viện → phòng + loại theo thư mục: <c>Phòng\Loại\Tên.dwg</c>, <c>Phòng\Tên.dwg</c>, hoặc ngay gốc (chưa xếp — file cũ giữ chỗ). <paramref name="key"/> = đường dẫn tương đối.
        /// </summary>
        /// <param name="model">Dữ liệu trong file (mẫu ba mặt, hoặc hình để xem của file thường); null = chưa đọc.</param>
        public static FurnitureChoice FromFile(string key, FurnitureModel? model = null)
        {
            string[] parts = (key ?? string.Empty).Normalize(NormalizationForm.FormC).Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            string room = parts.Length > 1 ? parts[0] : FurnitureRooms.Unsorted;
            FurnitureModel? own = model?.Loose == false ? model : null; // file thường: cỡ + số đo không có trong file
            return new FurnitureChoice(FurnitureSource.File, key ?? string.Empty, Path.GetFileNameWithoutExtension(parts.LastOrDefault() ?? string.Empty),
                parts.Length > 1 ? room : "Thư viện cá nhân", own?.Width ?? 0, own?.Depth ?? 0)
            {
                Rooms = new[] { room },
                Topic = parts.Length > 2 ? parts[1] : own?.Topic ?? string.Empty,
                Code = own?.Code ?? string.Empty,
                Height = own?.Height ?? 0,
                Elevation = own?.Elevation ?? 0,
                Clear = own?.Clear ?? 0,
                Middle = own?.Middle ?? 0,
                Model = model,
            };
        }

        /// <summary>Đường dẫn tương đối cho món mới: <c>Phòng\Loại\Tên.dwg</c>; phòng "Chưa xếp" / "Trong bản vẽ" → ngay gốc. Tên trùng → "Tên (2)".</summary>
        public static string NewFile(string room, string topic, string name, IEnumerable<string> existing)
        {
            string folder = room == FurnitureRooms.Unsorted || room == FurnitureRooms.Drawing || string.IsNullOrWhiteSpace(room) ? string.Empty
                : Walls.DoorFolderLibrary.SafeName(room) + "\\" + Walls.DoorFolderLibrary.SafeName(topic, FurnitureModelRules.NewTopic) + "\\";
            IEnumerable<string> taken = (existing ?? Enumerable.Empty<string>()).Where(f => f.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && f.IndexOf('\\', folder.Length) < 0)
                .Select(f => Path.GetFileNameWithoutExtension(f.Substring(folder.Length)));
            return folder + Walls.DoorFolderLibrary.UniqueName(name, taken) + ".dwg";
        }

        private static bool Has(IEnumerable<string> list, string value) => list.Any(v => string.Equals(v, value, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Danh sách "Đặt lần lượt": xong món này tự sang món kế, N bỏ qua, bấm tên = nhảy tới. Thuần — test <c>FurnitureLibraryTests</c>.</summary>
    public sealed class FurnitureQueue
    {
        private readonly List<string> _ids;

        public FurnitureQueue(IEnumerable<string>? ids)
        {
            _ids = (ids ?? Enumerable.Empty<string>()).Where(i => !string.IsNullOrEmpty(i)).ToList();
        }

        public IReadOnlyList<string> Ids => _ids;

        public int Index { get; private set; }

        /// <summary>Món đang tới lượt; hết danh sách → null.</summary>
        public string? Current => Index < _ids.Count ? _ids[Index] : null;

        /// <summary>Sang món kế; trả món đó hoặc null khi đã hết.</summary>
        public string? Next()
        {
            Index = Math.Min(Index + 1, _ids.Count);
            return Current;
        }

        public string? JumpTo(int index)
        {
            if (index >= 0 && index < _ids.Count)
            {
                Index = index;
            }

            return Current;
        }
    }
}
