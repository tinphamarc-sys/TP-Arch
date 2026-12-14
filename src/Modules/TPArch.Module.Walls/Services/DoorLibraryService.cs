using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Thư viện cửa TP_Doors cho mini panel cửa (spec walls/door-folder-library.md câu 4, 9): danh sách mẫu theo phần / nhóm kèm hình demo, Bộ cửa → chi tiết vẽ,
    /// lưu 3 mặt của cửa thành Bộ cửa mới. Chỉ đọc / ghi thư mục, không đụng bản vẽ.
    /// </summary>
    internal sealed class DoorLibraryService : IDoorLibraryService
    {
        private readonly DoorLibraryStore _store;

        public DoorLibraryService(DoorLibraryStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public IReadOnlyList<DoorLibraryEntry> SampleModels() =>
            Items(DoorLibrarySection.Set).Where(e => e.Preview != null).ToList();

        public IReadOnlyList<DoorLibraryEntry> Items(string section)
        {
            DoorLibraryScan scan = _store.Scan();
            List<string> groups = scan.Groups.TryGetValue(section, out List<string>? list) ? list : new List<string>();
            return scan.Items.Where(i => i.Section == section && i.Entry != null && i.Entry.Validate().Count == 0)
                .OrderBy(i => GroupIndex(groups, i.Group)).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(ToEntry).ToList();
        }

        public IReadOnlyList<string> Groups(string section) =>
            _store.Scan().Groups.TryGetValue(section, out List<string>? list) ? list.ToList() : new List<string>();

        public OpeningStyle? StyleOf(string modelId) => _store.Load().Find(modelId)?.Style?.Clone();

        public string DefaultGroup(bool window) => DoorFolderLibrary.DefaultGroup(window ? DoorSymbol.Window : DoorSymbol.Door1);

        public string Save(string name, string group, OpeningStyle style, double width, double height, double sill, bool window)
        {
            if (style is null)
            {
                throw new ArgumentNullException(nameof(style));
            }

            DoorModel model = DoorModel.CreateNew(string.IsNullOrWhiteSpace(name) ? "Bộ cửa" : name.Trim());
            model.DoorTypeId = window ? "window" : "door";
            model.Symbol = window ? DoorSymbol.Window : DoorSymbol.Door1;
            model.Width = width;
            model.Height = height;
            model.SillHeight = sill;
            model.Style = style.Clone();
            model.Style.ModelId = string.Empty;
            model.Style.ModelName = string.Empty;
            string target = string.IsNullOrWhiteSpace(group) ? DefaultGroup(window) : group;
            return _store.Add(DoorLibrarySection.Set, target, model.Name, DoorLibraryRecord.ForSet(model)).Name;
        }

        /// <summary>Mục thư viện → mục hiển thị (hình demo, cỡ, nhóm).</summary>
        internal static DoorLibraryEntry ToEntry(DoorLibraryItem item)
        {
            DoorLibraryRecord record = item.Entry!;
            (double w, double h) = record.Size;
            return new DoorLibraryEntry(record.Id, item.Name)
            {
                Section = item.Section,
                Group = item.Group,
                Path = item.Path,
                Size = w > 0 ? $"{N(w)} × {N(h)}" : string.Empty,
                Plan = record.SampleOf(DoorViewKind.Plan),
                Elevation = record.SampleOf(DoorViewKind.Elevation),
                Cut = record.SampleOf(DoorViewKind.Section),
                Note = record.Note ?? string.Empty,
            };
        }

        private static int GroupIndex(List<string> groups, string group)
        {
            int index = groups.FindIndex(g => string.Equals(g, group, StringComparison.OrdinalIgnoreCase));
            return index < 0 ? int.MaxValue : index;
        }

        private static string N(double value) => value.ToString("0", CultureInfo.InvariantCulture);
    }
}
