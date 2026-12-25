using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Persistence;

namespace TPArch.Core.Shortcuts
{
    /// <summary>
    /// Phím tắt của người dùng (người dùng yêu cầu 27/10, spec docs/specs/ui/shortcuts.md): file %AppData%\TPArch\shortcuts.json.
    /// - <see cref="Aliases"/>: gõ tắt lệnh như AutoCAD (TT = vẽ tường) — ghi vào acad.pgp trong một khối riêng của TP-Arch;
    /// - <see cref="Keys"/>: phím một chạm TRONG lệnh vẽ (lật, vào / ra, đổi đường vẽ…), mặc định ở vùng tay trái như CAD.
    /// </summary>
    [DataContract]
    public sealed class ShortcutSet
    {
        /// <summary>2 (28/10): gõ tắt bo tường đổi BG → F1 (như FILLET của AutoCAD + 1 — quy tắc AGENTS.md mục 21), thêm BD (bo góc đặc).</summary>
        public const int CurrentVersion = 10;

        [DataMember(Name = "version", Order = 1)]
        public int Version { get; set; } = CurrentVersion;

        [DataMember(Name = "aliases", Order = 2)]
        public List<CommandAlias> Aliases { get; set; } = new List<CommandAlias>();

        [DataMember(Name = "keys", Order = 3)]
        public List<ToolKey> Keys { get; set; } = new List<ToolKey>();

        public ShortcutSet Clone() => ShortcutRules.Deserialize(ShortcutRules.Serialize(this));

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Aliases ??= new List<CommandAlias>();
            Keys ??= new List<ToolKey>();
            Aliases.RemoveAll(a => a is null);
            Keys.RemoveAll(k => k is null);
        }
    }

    /// <summary>Gõ tắt → lệnh TP-Arch.</summary>
    [DataContract]
    public sealed class CommandAlias
    {
        public CommandAlias()
        {
        }

        public CommandAlias(string alias, string command)
        {
            Alias = alias;
            Command = command;
        }

        [DataMember(Name = "alias", Order = 1)]
        public string Alias { get; set; } = string.Empty;

        [DataMember(Name = "command", Order = 2)]
        public string Command { get; set; } = string.Empty;
    }

    /// <summary>Phím một chạm cho một thao tác trong lệnh (<see cref="ToolActions"/>).</summary>
    [DataContract]
    public sealed class ToolKey
    {
        public ToolKey()
        {
        }

        public ToolKey(string action, string key)
        {
            Action = action;
            Key = key;
        }

        [DataMember(Name = "action", Order = 1)]
        public string Action { get; set; } = string.Empty;

        [DataMember(Name = "key", Order = 2)]
        public string Key { get; set; } = string.Empty;
    }

    /// <summary>Thao tác trong lệnh có phím một chạm. Space luôn = xong (như AutoCAD), Esc = hủy — không gán được.</summary>
    public static class ToolActions
    {
        public const string Flip = "flip";         // Cửa: lật bản lề trái ↔ phải; hốc: lật mặt khoét; chỉ trần: lật phía tường (21/12); đồ nội thất: lật gương (23/12)
        public const string Swing = "swing";       // Cửa mở vào ↔ ra; trên mặt cắt / mặt đứng: lật cửa có mẫu (25/12)
        public const string Cycle = "cycle";       // Tường: đổi đường vẽ (mép trái → tim → mép phải); cấu kiện trên mặt cắt: canh mép / tim (24/12)
        public const string Distance = "distance"; // Gõ số ngay trên dim tạm: tường đang vẽ → tường bên cạnh / dài; cửa → nách; cấu kiện trên mặt cắt (24/12)
        public const string Center = "center";     // Cửa: bật / tắt hút vào giữa
        public const string Params = "params";     // Cửa: thông số riêng
        public const string SheetToggle = "sheet"; // Ký hiệu trích đoạn đang chọn: đến khung bản vẽ ↔ về ký hiệu (10/11)
        public const string Edges = "edges";       // Cửa: bấm hai mép ô cửa (22/12, spec door-free-place)
        public const string Rotate = "rotate";     // Cửa đứng riêng (chỗ trống) / đồ nội thất: xoay 90° (23/12); trên mặt cắt: dầm cắt ngang ↔ nhìn dọc, cột đổi cạnh (24/12)
        public const string Code1 = "code1";       // Cửa / đồ nội thất: đổi sang mã, món gần đây thứ 1…5 (ô hình trên mini panel)
        public const string Code2 = "code2";
        public const string Code3 = "code3";
        public const string Code4 = "code4";
        public const string Code5 = "code5";
        public const string Library = "library";   // Đồ nội thất: mở / gập Thư viện trên mini panel (23/12)
        public const string Skip = "skip";         // Đồ nội thất: đặt lần lượt — bỏ qua món này (23/12)
        public const string Sample = "sample";     // Đồ nội thất: lấy mẫu từ bản vẽ vào thư viện (23/12)

        /// <summary>Thao tác "đổi mã gần đây" theo thứ tự ô 1…5.</summary>
        public static readonly IReadOnlyList<string> Codes = new[] { Code1, Code2, Code3, Code4, Code5 };

        /// <summary>(mã, tên hiện, phím mặc định, lệnh dùng) — thứ tự hiện trên bảng Phím tắt.</summary>
        public static readonly IReadOnlyList<(string Id, string Name, string Default, string Tool)> All = new[]
        {
            (Cycle, "Đổi đường vẽ / canh mép", "F", "Tường, Cột, Dầm, Sàn"),
            (Flip, "Lật bản lề / mặt hốc / chỉ / đồ", "F", "Cửa, Hốc, Chỉ trần, Đồ nội thất"),
            (Swing, "Mở vào / ra", "V", "Cửa"),
            (Distance, "Gõ số trên dim tạm", "Tab", "Tường, Cột, Dầm, Sàn, Cửa, Hốc, Đồ nội thất"),
            (Center, "Hút giữa", "G", "Cửa"),
            (Params, "Thông số riêng", "T", "Cửa"),
            (Edges, "Hai mép ô cửa", "W", "Cửa"),
            (Rotate, "Xoay 90°", "R", "Cột, Dầm, Cửa, Đồ nội thất"),
            (Code1, "Mã / món gần đây 1", "1", "Cửa, Đồ nội thất"),
            (Code2, "Mã / món gần đây 2", "2", "Cửa, Đồ nội thất"),
            (Code3, "Mã / món gần đây 3", "3", "Cửa, Đồ nội thất"),
            (Code4, "Mã / món gần đây 4", "4", "Cửa, Đồ nội thất"),
            (Code5, "Mã / món gần đây 5", "5", "Cửa, Đồ nội thất"),
            (Library, "Thư viện", "T", "Đồ nội thất"),
            (Skip, "Bỏ qua món", "N", "Đồ nội thất"),
            (Sample, "Lấy mẫu từ bản vẽ", "S", "Đồ nội thất"),
            (SheetToggle, "Đến / về bản vẽ", "Tab", "Trích đoạn, hướng nhìn"),
        };

        /// <summary>Thao tác chạy trong cùng một lệnh (phím không được trùng nhau).</summary>
        public static readonly IReadOnlyList<string[]> Groups = new[]
        {
            new[] { Cycle, Distance, Rotate, Swing },
            new[] { Flip, Swing, Distance, Center, Params, Edges, Rotate, Code1, Code2, Code3, Code4, Code5 },
            new[] { Flip, Distance, Rotate, Code1, Code2, Code3, Code4, Code5, Library, Skip, Sample },
            new[] { SheetToggle },
        };

        /// <summary>
        /// Thao tác bấm khi KHÔNG có lệnh (đang chọn đối tượng của tool): chỉ Tab — chữ / số sẽ nuốt chữ đầu của lệnh AutoCAD người dùng gõ (AGENTS.md mục 20). Gán khác → dùng Tab.
        /// </summary>
        public static readonly IReadOnlyCollection<string> OutsideCommand = new[] { SheetToggle };
    }

    /// <summary>Quy tắc phím tắt: mặc định, kiểm tra, tra cứu, mã phím, khối acad.pgp. Thuần — test <c>ShortcutTests</c>.</summary>
    public static class ShortcutRules
    {
        // Chỉ chữ ASCII: acad.pgp có thể là ANSI — đọc / ghi giữ nguyên byte phần của AutoCAD (Latin-1), phần TP-Arch không dấu.
        public const string PgpBegin = "; ==== TP-Arch shortcuts (sua trong TP-Arch > Phim tat, khong sua tay doan nay) ====";
        public const string PgpEnd = "; ==== end TP-Arch ====";

        /// <summary>Phím được gán cho thao tác trong lệnh: chữ A–Z, số 0–9, Tab. (Space = xong, Esc = hủy, Enter = xong.)</summary>
        public static bool IsAssignableKey(string? key)
        {
            string k = NormalizeKey(key);
            return k == "Tab" || (k.Length == 1 && ((k[0] >= 'A' && k[0] <= 'Z') || (k[0] >= '0' && k[0] <= '9')));
        }

        public static string NormalizeKey(string? key)
        {
            string k = (key ?? string.Empty).Trim();
            return string.Equals(k, "tab", StringComparison.OrdinalIgnoreCase) ? "Tab" : k.ToUpperInvariant();
        }

        /// <summary>Mã phím Windows (VK) của phím đã chuẩn hóa; 0 = không hợp lệ.</summary>
        public static int VirtualKey(string? key)
        {
            string k = NormalizeKey(key);
            if (k == "Tab")
            {
                return 0x09;
            }

            return IsAssignableKey(k) ? k[0] : 0; // VK của A–Z, 0–9 trùng mã ASCII chữ hoa
        }

        /// <summary>Gõ tắt hợp lệ: 1–8 ký tự A–Z / 0–9, bắt đầu bằng chữ.</summary>
        public static bool IsValidAlias(string? alias)
        {
            string a = NormalizeAlias(alias);
            return a.Length >= 1 && a.Length <= 8 && a[0] >= 'A' && a[0] <= 'Z' && a.All(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'));
        }

        public static string NormalizeAlias(string? alias) => (alias ?? string.Empty).Trim().ToUpperInvariant();

        /// <summary>Bộ mặc định: gõ tắt các lệnh vẽ hay dùng + phím trong lệnh ở vùng tay trái.</summary>
        public static ShortcutSet Defaults()
        {
            var set = new ShortcutSet();
            foreach ((string alias, string command, _) in DefaultAliases)
            {
                set.Aliases.Add(new CommandAlias(alias, command));
            }

            foreach (var action in ToolActions.All)
            {
                set.Keys.Add(new ToolKey(action.Id, action.Default));
            }

            return set;
        }

        /// <summary>Gõ tắt mặc định (người dùng đổi / xóa được): (gõ tắt, lệnh, tên lệnh để hiện).</summary>
        public static readonly IReadOnlyList<(string Alias, string Command, string Label)> DefaultAliases = new[]
        {
            ("TT", "TPA_WALL_DRAW", "Vẽ tường"),
            ("HT", "TPA_NICHE_ADD", "Hốc tường"),
            ("CC", "TPA_OPENING_ADD", "Đặt cửa"),
            ("BR1", "TPA_WALL_SPLIT", "Tách tường (như BREAK)"),
            ("J1", "TPA_WALL_MERGE", "Gộp tường (như JOIN)"),
            ("X1", "TPA_WALL_EXPLODE", "Tách rời tường (như EXPLODE)"),
            ("F1", "TPA_WALL_FILLET", "Bo tường (như FILLET)"),
            ("CHA1", "TPA_WALL_CHAMFER", "Vát tường (như CHAMFER)"),
            ("TR1", "TPA_WALL_TRIMCAD", "Cắt tường (như TRIM)"),
            ("EX1", "TPA_WALL_EXTEND", "Kéo dài tường (như EXTEND)"),
            ("O1", "TPA_WALL_OFFSET", "Offset tường (như OFFSET)"),
            ("CO1", "TPA_WALL_COPY", "Chép tường (như COPY)"),
            ("AR1", "TPA_WALL_ARRAY", "Mảng tường (như ARRAY)"),
            ("CT", "TPA_COLUMN_PLACE", "Đặt cột"),
            ("DM", "TPA_BEAM_DRAW", "Vẽ dầm"),
            ("SN", "TPA_SLAB_PICK", "Sàn"),
            ("PG", "TPA_ROOM_PLACE", "Phòng"),
            ("VT", "TPA_GRID_AXIS", "Vẽ trục"),
        };

        /// <summary>Phím của một thao tác (chưa gán → mặc định).</summary>
        public static string KeyOf(ShortcutSet? set, string action)
        {
            ToolKey? key = set?.Keys.FirstOrDefault(k => string.Equals(k.Action, action, StringComparison.Ordinal));
            if (key != null && IsAssignableKey(key.Key) && (!ToolActions.OutsideCommand.Contains(action) || NormalizeKey(key.Key) == "Tab"))
            {
                return NormalizeKey(key.Key);
            }

            return ToolActions.All.FirstOrDefault(a => a.Id == action).Default ?? string.Empty;
        }

        /// <summary>Lệnh của một gõ tắt (không có → null).</summary>
        public static string? CommandOf(ShortcutSet? set, string? alias)
        {
            string a = NormalizeAlias(alias);
            return set?.Aliases.FirstOrDefault(x => NormalizeAlias(x.Alias) == a)?.Command;
        }

        /// <summary>Gõ tắt (đầu tiên) của một lệnh — rỗng nếu chưa gán.</summary>
        public static string AliasOf(ShortcutSet? set, string? command)
        {
            CommandAlias? alias = set?.Aliases.FirstOrDefault(x =>
                string.Equals(x.Command?.Trim(), command?.Trim(), StringComparison.OrdinalIgnoreCase) && NormalizeAlias(x.Alias).Length > 0);
            return alias is null ? string.Empty : NormalizeAlias(alias.Alias);
        }

        /// <summary>Chú thích rê chuột của nút lệnh: "Tên lệnh · gõ tắt" (AGENTS.md mục 21 — người không nhớ gõ tắt vẫn bấm icon, rê chuột thấy gõ tắt).</summary>
        public static string Tooltip(ShortcutSet? set, string command, string name)
        {
            string alias = AliasOf(set, command);
            return alias.Length == 0 ? name : $"{name} · {alias}";
        }

        /// <summary>
        /// Lỗi / cảnh báo của bộ phím tắt (tiếng Việt). <paramref name="acadAliases"/> = gõ tắt có sẵn của AutoCAD (đọc từ acad.pgp, ngoài khối
        /// TP-Arch) → trùng thì cảnh báo "đè" (khối TP-Arch nằm cuối file nên thắng).
        /// </summary>
        public static List<string> Problems(ShortcutSet set, IReadOnlyDictionary<string, string>? acadAliases = null)
        {
            if (set is null)
            {
                throw new ArgumentNullException(nameof(set));
            }

            var problems = new List<string>();
            foreach (CommandAlias alias in set.Aliases.Where(a => !IsValidAlias(a.Alias)))
            {
                problems.Add($"Gõ tắt \"{alias.Alias}\" không hợp lệ (1–8 chữ / số, bắt đầu bằng chữ).");
            }

            foreach (var group in set.Aliases.Where(a => IsValidAlias(a.Alias)).GroupBy(a => NormalizeAlias(a.Alias)).Where(g => g.Count() > 1))
            {
                problems.Add($"Gõ tắt \"{group.Key}\" dùng cho {group.Count()} lệnh.");
            }

            if (acadAliases != null)
            {
                foreach (CommandAlias alias in set.Aliases.Where(a => IsValidAlias(a.Alias)))
                {
                    if (acadAliases.TryGetValue(NormalizeAlias(alias.Alias), out string? command))
                    {
                        problems.Add($"Gõ tắt \"{NormalizeAlias(alias.Alias)}\" đè lệnh AutoCAD {command}.");
                    }
                }
            }

            foreach (ToolKey key in set.Keys.Where(k => !IsAssignableKey(k.Key)))
            {
                problems.Add($"Phím \"{key.Key}\" không gán được (chỉ chữ, số, Tab; Space = xong).");
            }

            foreach (ToolKey key in set.Keys.Where(k => ToolActions.OutsideCommand.Contains(k.Action) && IsAssignableKey(k.Key) && NormalizeKey(k.Key) != "Tab"))
            {
                string name = ToolActions.All.First(x => x.Id == key.Action).Name;
                problems.Add($"\"{name}\" chỉ gán được Tab — chữ / số sẽ chặn gõ lệnh AutoCAD.");
            }

            foreach (string[] group in ToolActions.Groups)
            {
                foreach (var same in group.GroupBy(a => KeyOf(set, a)).Where(g => g.Count() > 1))
                {
                    string names = string.Join(", ", same.Select(a => ToolActions.All.First(x => x.Id == a).Name));
                    problems.Add($"Phím {same.Key} trùng trong cùng lệnh: {names}.");
                }
            }

            return problems;
        }

        /// <summary>Gõ tắt trong nội dung acad.pgp (bỏ khối TP-Arch): GÕ_TẮT → LỆNH.</summary>
        public static Dictionary<string, string> ParsePgp(string? text)
        {
            var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in WithoutBlock(text ?? string.Empty).Split('\n'))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith(";", StringComparison.Ordinal))
                {
                    continue;
                }

                int comma = trimmed.IndexOf(',');
                if (comma <= 0)
                {
                    continue;
                }

                string alias = NormalizeAlias(trimmed.Substring(0, comma));
                string rest = trimmed.Substring(comma + 1).Trim();
                if (rest.StartsWith("*", StringComparison.Ordinal) && IsValidAlias(alias))
                {
                    aliases[alias] = rest.Substring(1).Trim().ToUpperInvariant();
                }
            }

            return aliases;
        }

        /// <summary>Nội dung acad.pgp mới: bỏ khối TP-Arch cũ, thêm khối mới ở CUỐI file (gõ tắt cuối file thắng). Không có gõ tắt → chỉ bỏ khối.</summary>
        public static string MergePgp(string? existing, IEnumerable<CommandAlias> aliases)
        {
            string text = WithoutBlock(existing ?? string.Empty).TrimEnd('\r', '\n', ' ', '\t');
            List<CommandAlias> valid = (aliases ?? Enumerable.Empty<CommandAlias>())
                .Where(a => IsValidAlias(a.Alias) && !string.IsNullOrWhiteSpace(a.Command))
                .GroupBy(a => NormalizeAlias(a.Alias)).Select(g => g.First()).ToList();
            var builder = new StringBuilder(text);
            if (valid.Count > 0)
            {
                builder.Append("\r\n\r\n").Append(PgpBegin).Append("\r\n");
                foreach (CommandAlias alias in valid)
                {
                    builder.Append(NormalizeAlias(alias.Alias).PadRight(8)).Append(",*").Append(alias.Command.Trim().ToUpperInvariant()).Append("\r\n");
                }

                builder.Append(PgpEnd);
            }

            return builder.Append("\r\n").ToString();
        }

        public static string Serialize(ShortcutSet set) => JsonCodec.Serialize(set ?? throw new ArgumentNullException(nameof(set)));

        /// <summary>Đọc shortcuts.json; hỏng / rỗng → mặc định. Thao tác mới (phiên bản sau) chưa có phím → thêm phím mặc định.</summary>
        public static ShortcutSet Deserialize(string? json)
        {
            ShortcutSet set;
            try
            {
                set = string.IsNullOrWhiteSpace(json) ? Defaults() : JsonCodec.Deserialize<ShortcutSet>(json!) ?? Defaults();
            }
            catch (Exception)
            {
                return Defaults();
            }

            foreach (var action in ToolActions.All.Where(a => set.Keys.All(k => k.Action != a.Id)))
            {
                set.Keys.Add(new ToolKey(action.Id, action.Default));
            }

            Migrate(set);
            return set;
        }

        /// <summary>
        /// Nâng bộ phím đã lưu lên <see cref="ShortcutSet.CurrentVersion"/>. v1 → v2: gõ tắt mặc định cũ BG của bo tường → F1 (giữ nếu người dùng đã đổi khác hoặc F1
        /// đã dùng); thêm BD cho bo góc đặc nếu lệnh đó chưa có gõ tắt và BD còn trống. v2 → v3: thêm gõ tắt các lệnh theo nhịp AutoCAD (CHA1, TR1, EX1, O1, CO1, AR1)
        /// cho lệnh chưa có gõ tắt, nếu gõ tắt đó còn trống. v3 → v4: tách / gộp theo BREAK / JOIN — TC → BR1, GT → J1 (nếu người dùng chưa đổi và gõ tắt mới còn
        /// trống); bỏ gõ tắt của lệnh bo góc đặc riêng (đã thành tùy chọn T của bo / vát tường). v4 → v5: thêm X1 (tách rời tường như EXPLODE) nếu lệnh chưa có
        /// gõ tắt và X1 còn trống. v5 → v6 (góp ý 29/10: Tab và F khi vẽ tường cùng việc): đổi đường vẽ Tab → F, Tab nhường cho gõ số trên dim tạm (giữ nếu người
        /// dùng đã đổi phím khác Tab, hoặc đã gán F cho gõ số). v6 → v7 (10/11, bản thử): từng thêm gõ tắt BV cho "đến bản vẽ"; v7 → v8: người dùng đổi sang phím Tab (thao tác
        /// <see cref="ToolActions.SheetToggle"/>) → bỏ gõ tắt BV của lệnh đó (gõ tắt người dùng tự đặt khác BV thì giữ). v8 → v9 (V4 06/12): bỏ mọi gõ tắt của
        /// TPA_LEVEL_UP / TPA_LEVEL_DOWN (lệnh đã bỏ). v9 → v10 (18/12): thêm HT cho Hốc tường nếu lệnh chưa có gõ tắt và HT còn trống.
        /// </summary>
        private static void Migrate(ShortcutSet set)
        {
            bool Used(string alias) => set.Aliases.Any(a => string.Equals(NormalizeAlias(a.Alias), alias, StringComparison.Ordinal));
            if (set.Version < 2)
            {
                CommandAlias? fillet = set.Aliases.FirstOrDefault(a =>
                    string.Equals(NormalizeAlias(a.Alias), "BG", StringComparison.Ordinal) && string.Equals(a.Command, "TPA_WALL_FILLET", StringComparison.OrdinalIgnoreCase));
                if (fillet != null && !Used("F1"))
                {
                    fillet.Alias = "F1";
                }

                if (!set.Aliases.Any(a => string.Equals(a.Command, "TPA_WALL_CORNERFILL", StringComparison.OrdinalIgnoreCase)) && !Used("BD"))
                {
                    set.Aliases.Add(new CommandAlias("BD", "TPA_WALL_CORNERFILL"));
                }
            }

            if (set.Version < 3)
            {
                foreach (string command in new[] { "TPA_WALL_CHAMFER", "TPA_WALL_TRIMCAD", "TPA_WALL_EXTEND", "TPA_WALL_OFFSET", "TPA_WALL_COPY", "TPA_WALL_ARRAY" })
                {
                    string alias = DefaultAliases.First(d => d.Command == command).Alias;
                    if (!set.Aliases.Any(a => string.Equals(a.Command, command, StringComparison.OrdinalIgnoreCase)) && !Used(alias))
                    {
                        set.Aliases.Add(new CommandAlias(alias, command));
                    }
                }
            }

            if (set.Version < 4)
            {
                set.Aliases.RemoveAll(a => string.Equals(a.Command, "TPA_WALL_CORNERFILL", StringComparison.OrdinalIgnoreCase));
                foreach ((string old, string command, string alias) in new[] { ("TC", "TPA_WALL_SPLIT", "BR1"), ("GT", "TPA_WALL_MERGE", "J1") })
                {
                    CommandAlias? found = set.Aliases.FirstOrDefault(a =>
                        string.Equals(NormalizeAlias(a.Alias), old, StringComparison.Ordinal) && string.Equals(a.Command, command, StringComparison.OrdinalIgnoreCase));
                    if (found != null && !Used(alias))
                    {
                        found.Alias = alias;
                    }
                }
            }

            if (set.Version < 5 && !set.Aliases.Any(a => string.Equals(a.Command, "TPA_WALL_EXPLODE", StringComparison.OrdinalIgnoreCase)) && !Used("X1"))
            {
                set.Aliases.Add(new CommandAlias("X1", "TPA_WALL_EXPLODE"));
            }

            if (set.Version < 6 && KeyOf(set, ToolActions.Cycle) == "Tab" && KeyOf(set, ToolActions.Distance) != "F")
            {
                ToolKey? cycle = set.Keys.FirstOrDefault(k => string.Equals(k.Action, ToolActions.Cycle, StringComparison.Ordinal));
                if (cycle != null)
                {
                    cycle.Key = "F";
                }
            }

            if (set.Version < 8)
            {
                set.Aliases.RemoveAll(a => string.Equals(NormalizeAlias(a.Alias), "BV", StringComparison.Ordinal)
                    && string.Equals(a.Command, "TPA_DEPLOY_SHEET_GOTO", StringComparison.OrdinalIgnoreCase));
            }

            if (set.Version < 9)
            {
                // V4 (06/12): bỏ lệnh lên / xuống tầng đang vẽ — gõ tắt trỏ tới hai lệnh đó (LT / XT hay người dùng tự đặt) không còn tác dụng.
                set.Aliases.RemoveAll(a => string.Equals(a.Command, "TPA_LEVEL_UP", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(a.Command, "TPA_LEVEL_DOWN", StringComparison.OrdinalIgnoreCase));
            }

            if (set.Version < 10 && !set.Aliases.Any(a => string.Equals(a.Command, "TPA_NICHE_ADD", StringComparison.OrdinalIgnoreCase)) && !Used("HT"))
            {
                set.Aliases.Add(new CommandAlias("HT", "TPA_NICHE_ADD")); // hốc tường (spec walls/niche.md, 18/12)
            }

            set.Version = ShortcutSet.CurrentVersion;
        }

        private static string WithoutBlock(string text)
        {
            int begin = text.IndexOf(PgpBegin, StringComparison.Ordinal);
            if (begin < 0)
            {
                return text;
            }

            int end = text.IndexOf(PgpEnd, begin, StringComparison.Ordinal);
            int stop = end < 0 ? text.Length : end + PgpEnd.Length;
            return text.Substring(0, begin) + text.Substring(stop);
        }
    }
}
