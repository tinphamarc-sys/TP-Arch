using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Thư viện cửa cá nhân cho mini panel cửa (spec walls/door-views.md — "nút lưu để giữ lại làm thư viện cửa tái sử dụng được"): dùng CHÍNH thư viện model cửa đã có
    /// (<see cref="DoorLibraryStore"/>, <c>%AppData%\TPArch\DoorLibrary</c>) — mẫu 3 mặt nằm trong <see cref="DoorModel.Style"/>. Chỉ đọc / ghi file, không đụng bản vẽ.
    /// </summary>
    internal sealed class DoorLibraryService : IDoorLibraryService
    {
        private readonly DoorLibraryStore _store;

        public DoorLibraryService(DoorLibraryStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public IReadOnlyList<DoorLibraryEntry> SampleModels() =>
            _store.Load().Models.Where(m => (m.Style?.Samples?.Count ?? 0) > 0).OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(m => new DoorLibraryEntry(m.Id, m.Name)).ToList();

        public OpeningStyle? StyleOf(string modelId) => _store.Load().Find(modelId)?.Style?.Clone();

        public string Save(string name, OpeningStyle style, double width, double height, double sill, bool window)
        {
            if (style is null)
            {
                throw new ArgumentNullException(nameof(style));
            }

            DoorLibrary library = _store.Load();
            DoorModel model = DoorModel.CreateNew(library.UniqueName(string.IsNullOrWhiteSpace(name) ? "Mẫu cửa" : name.Trim()));
            model.DoorTypeId = window ? "window" : "door";
            model.Symbol = window ? DoorSymbol.Window : DoorSymbol.Door1;
            model.Width = width;
            model.Height = height;
            model.SillHeight = sill;
            model.Style = style.Clone();
            model.Style.ModelId = model.Id;
            model.Style.ModelName = model.Name;
            library.Models.Add(model);
            _store.Save(library);
            return model.Name;
        }
    }
}
